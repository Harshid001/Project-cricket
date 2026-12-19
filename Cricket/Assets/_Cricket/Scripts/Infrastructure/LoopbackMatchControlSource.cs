using System;
using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text;
using UnityEngine;
using CricketGame.Gameplay;

namespace CricketGame.Infrastructure
{
    /// <summary>Which end of the loopback link this component is playing.</summary>
    public enum MatchTransportRole
    {
        Host,
        Client,
    }

    /// <summary>
    /// Loopback (127.0.0.1) transport shell for <see cref="IMatchControlSource"/>.
    ///
    /// <para>In <see cref="MatchTransportMode.LocalSingleMachine"/> (the default) no sockets
    /// are ever created and every command getter delegates straight to
    /// <see cref="upstream"/>.</para>
    ///
    /// <para><b>Host:</b> binds a UDP listener on 127.0.0.1:9750 for client command datagrams
    /// and sends <see cref="SimulationStateSnapshot"/> datagrams to 127.0.0.1:9751 from its
    /// own send socket. Command getters delegate to <see cref="upstream"/>; the most recent
    /// client commands are exposed as <c>Remote...</c> properties.</para>
    ///
    /// <para><b>Client:</b> binds a UDP listener on 127.0.0.1:9751 for snapshots and sends
    /// its local commands to 127.0.0.1:9750 every frame. Snapshots arrive on a background
    /// receive callback, are queued, and are applied on the main thread in <c>Update</c>;
    /// the most recent one is exposed as <see cref="LatestSnapshot"/>.</para>
    ///
    /// <para>Wire format is a two-character message tag followed by a <c>JsonUtility</c>
    /// payload. All payload types are plain public-field structs declared in
    /// <c>CricketGame.Gameplay.MatchControlCommands.cs</c>. No cricket rules live here.</para>
    ///
    /// <para>Sockets are opened in <c>Awake</c> only when <see cref="TransportMode"/> is
    /// already Host or Client; set it earlier (or call <see cref="StartTransport"/>) and the
    /// component tears everything down in <c>OnDestroy</c>. Port-in-use and other socket
    /// failures are logged once and leave <see cref="IsConnected"/> false instead of
    /// throwing.</para>
    /// </summary>
    public sealed class LoopbackMatchControlSource : MonoBehaviour, IMatchControlSource
    {
        /// <summary>UDP port the host listens on for client commands.</summary>
        public const int HostCommandPort = 9750;

        /// <summary>UDP port the client listens on for host snapshots.</summary>
        public const int ClientSnapshotPort = 9751;

        private const string TagBowlerPrep = "BP";
        private const string TagBowlerRelease = "BR";
        private const string TagBatterMove = "BM";
        private const string TagBatterShot = "BS";
        private const string TagBatterRun = "BN";
        private const string TagSnapshot = "SS";

        [Header("Local input")]
        [Tooltip("Source of this machine's own commands. Usually a LocalInputMatchControlSource.")]
        public IMatchControlSource upstream;

        [Tooltip("Optional inspector hook: a component implementing IMatchControlSource used when upstream is not assigned in code.")]
        [SerializeField] private MonoBehaviour upstreamBehaviour;

        [Header("Transport")]
        [Tooltip("LocalSingleMachine keeps all sockets closed. Set before Awake or call StartTransport.")]
        [SerializeField] private MatchTransportMode transportMode = MatchTransportMode.LocalSingleMachine;

        [Tooltip("Host listens for commands and broadcasts snapshots; Client sends commands and receives snapshots.")]
        public MatchTransportRole TransportRole = MatchTransportRole.Host;

        /// <summary>
        /// Which transport path is active. Use <see cref="StartTransport"/> to change it at
        /// runtime; assigning directly does not open or close sockets.
        /// </summary>
        public MatchTransportMode TransportMode
        {
            get => transportMode;
            set => transportMode = value;
        }

        [Header("Status (read only)")]
        [SerializeField] private bool isConnected;
        [SerializeField] private int receivedMessageCount;

        private readonly ConcurrentQueue<string> incoming = new ConcurrentQueue<string>();

        private UdpClient listener;
        private UdpClient sender;
        private IPEndPoint commandDestination;
        private IPEndPoint snapshotDestination;

        private volatile bool shuttingDown;
        private bool socketErrorLogged;
        private bool listening;

        /// <summary>Most recent snapshot received from the host (client role) or submitted locally (host role).</summary>
        public SimulationStateSnapshot LatestSnapshot { get; private set; } = SimulationStateSnapshot.Empty;

        /// <summary>True once the socket pair is open and has not failed.</summary>
        public bool IsConnected => isConnected;

        /// <summary>Number of datagrams received so far (diagnostics).</summary>
        public int ReceivedMessageCount => receivedMessageCount;

        // Latest commands received from the client (host role).
        public BowlerPrepCommand RemoteBowlerPrep { get; private set; }
        public BowlerReleaseCommand RemoteBowlerRelease { get; private set; }
        public BatterMoveCommand RemoteBatterMove { get; private set; }
        public BatterShotCommand RemoteBatterShot { get; private set; }
        public BatterRunCommand RemoteBatterRun { get; private set; }

        public int LocalPerspectivePlayerIndex =>
            upstream != null ? upstream.LocalPerspectivePlayerIndex : 0;

        public event Action SwitchPerspectiveRequested
        {
            add { if (upstream != null) upstream.SwitchPerspectiveRequested += value; }
            remove { if (upstream != null) upstream.SwitchPerspectiveRequested -= value; }
        }

        // ------------------------------------------------------------------
        // Unity lifecycle
        // ------------------------------------------------------------------

        private void Awake()
        {
            if (upstream == null && upstreamBehaviour is IMatchControlSource source)
                upstream = source;

            if (TransportMode != MatchTransportMode.LocalSingleMachine)
                StartTransport(TransportMode, TransportRole);
        }

        private void OnDestroy()
        {
            StopTransport();
        }

        private void Update()
        {
            if (!isConnected)
                return;

            DrainIncoming();

            if (TransportMode == MatchTransportMode.LoopbackClient)
                SendLocalCommands();
        }

        // ------------------------------------------------------------------
        // Transport control
        // ------------------------------------------------------------------

        /// <summary>Switch transport mode at runtime. LocalSingleMachine tears the sockets down.</summary>
        public void StartTransport(MatchTransportMode mode, MatchTransportRole role)
        {
            StopTransport();

            TransportMode = mode;
            TransportRole = role;

            if (mode == MatchTransportMode.LocalSingleMachine)
                return;

            try
            {
                if (role == MatchTransportRole.Host)
                {
                    listener = new UdpClient(new IPEndPoint(IPAddress.Loopback, HostCommandPort));
                    sender = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
                    commandDestination = null;
                    snapshotDestination = new IPEndPoint(IPAddress.Loopback, ClientSnapshotPort);
                }
                else
                {
                    listener = new UdpClient(new IPEndPoint(IPAddress.Loopback, ClientSnapshotPort));
                    sender = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
                    commandDestination = new IPEndPoint(IPAddress.Loopback, HostCommandPort);
                    snapshotDestination = null;
                }

                shuttingDown = false;
                listening = true;
                listener.BeginReceive(OnReceive, listener);

                isConnected = true;
                socketErrorLogged = false;
            }
            catch (Exception ex)
            {
                LogSocketError("open", ex);
                isConnected = false;
                StopTransport();
            }
        }

        /// <summary>Close any sockets and return to a disconnected state.</summary>
        public void StopTransport()
        {
            shuttingDown = true;
            listening = false;
            isConnected = false;

            try
            {
                if (listener != null)
                {
                    listener.Close();
                    listener = null;
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[LoopbackMatchControlSource] listener close failed: {ex.Message}");
            }

            try
            {
                if (sender != null)
                {
                    sender.Close();
                    sender = null;
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[LoopbackMatchControlSource] sender close failed: {ex.Message}");
            }
        }

        // ------------------------------------------------------------------
        // IMatchControlSource (local player commands)
        // ------------------------------------------------------------------

        public BowlerPrepCommand GetBowlerPrepCommand() =>
            upstream != null ? upstream.GetBowlerPrepCommand() : default;

        public BowlerReleaseCommand GetBowlerReleaseCommand() =>
            upstream != null ? upstream.GetBowlerReleaseCommand() : default;

        public BatterMoveCommand GetBatterMoveCommand() =>
            upstream != null ? upstream.GetBatterMoveCommand() : default;

        public BatterShotCommand GetBatterShotCommand() =>
            upstream != null ? upstream.GetBatterShotCommand() : default;

        public BatterRunCommand GetBatterRunCommand() =>
            upstream != null ? upstream.GetBatterRunCommand() : default;

        // Camera preset keys are consumed on the local machine only; they are not
        // transported, so remote sources return no-op defaults. presetIndex -1 means
        // "no direct selection this frame"; default would wrongly select preset 0.
        public CameraControlCommand GetCameraCommand() =>
            upstream != null ? upstream.GetCameraCommand() : new CameraControlCommand { presetIndex = -1 };

        // ------------------------------------------------------------------
        // Snapshots
        // ------------------------------------------------------------------

        /// <summary>
        /// Host-side: publish a snapshot for the client. Safe to call every frame in any mode;
        /// in LocalSingleMachine it only updates <see cref="LatestSnapshot"/>.
        /// </summary>
        public void SubmitSnapshot(SimulationStateSnapshot snapshot)
        {
            LatestSnapshot = snapshot;

            if (!isConnected || TransportMode != MatchTransportMode.LoopbackHost || sender == null)
                return;

            Send(TagSnapshot, JsonUtility.ToJson(snapshot), snapshotDestination);
        }

        // ------------------------------------------------------------------
        // Receive path
        // ------------------------------------------------------------------

        private void OnReceive(IAsyncResult ar)
        {
            UdpClient client = ar.AsyncState as UdpClient;
            if (shuttingDown || client == null || client != listener)
                return;

            try
            {
                IPEndPoint from = new IPEndPoint(IPAddress.Any, 0);
                byte[] data = client.EndReceive(ar, ref from);
                if (data != null && data.Length > 0)
                {
                    incoming.Enqueue(Encoding.UTF8.GetString(data));
                    System.Threading.Interlocked.Increment(ref receivedMessageCount);
                }
            }
            catch (ObjectDisposedException)
            {
                return; // Closed during shutdown.
            }
            catch (SocketException)
            {
                // ICMP port-unreachable and similar transient loopback noise: re-arm.
            }
            catch (Exception ex)
            {
                LogSocketError("receive", ex);
            }

            // Re-arm the receive chain unless shutting down or the listener was swapped.
            try
            {
                if (!shuttingDown && listening && listener == client)
                    client.BeginReceive(OnReceive, client);
            }
            catch (ObjectDisposedException)
            {
            }
            catch (Exception ex)
            {
                LogSocketError("re-arm", ex);
            }
        }

        private void DrainIncoming()
        {
            while (incoming.TryDequeue(out string message))
            {
                if (string.IsNullOrEmpty(message) || message.Length < 3)
                    continue;

                string tag = message.Substring(0, 2);
                string json = message.Substring(2);

                try
                {
                    switch (tag)
                    {
                        case TagSnapshot:
                            LatestSnapshot = JsonUtility.FromJson<SimulationStateSnapshot>(json);
                            break;
                        case TagBowlerPrep:
                            RemoteBowlerPrep = JsonUtility.FromJson<BowlerPrepCommand>(json);
                            break;
                        case TagBowlerRelease:
                            RemoteBowlerRelease = JsonUtility.FromJson<BowlerReleaseCommand>(json);
                            break;
                        case TagBatterMove:
                            RemoteBatterMove = JsonUtility.FromJson<BatterMoveCommand>(json);
                            break;
                        case TagBatterShot:
                            RemoteBatterShot = JsonUtility.FromJson<BatterShotCommand>(json);
                            break;
                        case TagBatterRun:
                            RemoteBatterRun = JsonUtility.FromJson<BatterRunCommand>(json);
                            break;
                    }
                }
                catch (Exception ex)
                {
                    // Malformed datagrams are dropped, never fatal.
                    Debug.LogWarning($"[LoopbackMatchControlSource] Bad '{tag}' datagram: {ex.Message}");
                }
            }
        }

        // ------------------------------------------------------------------
        // Send path
        // ------------------------------------------------------------------

        private void SendLocalCommands()
        {
            if (upstream == null || sender == null || commandDestination == null)
                return;

            Send(TagBowlerPrep, JsonUtility.ToJson(upstream.GetBowlerPrepCommand()), commandDestination);
            Send(TagBowlerRelease, JsonUtility.ToJson(upstream.GetBowlerReleaseCommand()), commandDestination);
            Send(TagBatterMove, JsonUtility.ToJson(upstream.GetBatterMoveCommand()), commandDestination);
            Send(TagBatterShot, JsonUtility.ToJson(upstream.GetBatterShotCommand()), commandDestination);
            Send(TagBatterRun, JsonUtility.ToJson(upstream.GetBatterRunCommand()), commandDestination);
        }

        private void Send(string tag, string json, IPEndPoint destination)
        {
            if (destination == null || sender == null)
                return;

            try
            {
                string message = tag + json;
                byte[] data = Encoding.UTF8.GetBytes(message);
                sender.Send(data, data.Length, destination);
            }
            catch (SocketException)
            {
                // Loopback send failures are non-fatal for a shell transport.
            }
            catch (Exception ex)
            {
                LogSocketError("send", ex);
            }
        }

        private void LogSocketError(string operation, Exception ex)
        {
            if (socketErrorLogged)
                return;
            socketErrorLogged = true;
            Debug.LogWarning($"[LoopbackMatchControlSource] Socket {operation} failed ({TransportRole}): {ex.Message}");
        }
    }
}
