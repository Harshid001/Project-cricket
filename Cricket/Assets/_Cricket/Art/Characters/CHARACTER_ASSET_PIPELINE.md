# Cricket character asset pipeline

## Current asset status

Three original fictional, skinned human FBX characters are included under `Assets/_Cricket/Art/Characters/Players`: Ayaan Roy (batter), Kofi Mensah (bowler) and Elias Okoro (wicketkeeper). Each has an organic MakeHuman-derived body mesh, modeled face and hair, fitted procedural cricket-colour jersey/trousers, shoes, hand/finger geometry and a 65-bone game rig. The meshes are medium detail (about 48,000–62,000 triangles each), not primitive body proxies. See `Players/ART_SOURCE_LICENSES.md` for provenance.

Use **Tools > Cricket Arena > Build Humanoid Player Prefabs** after adding or replacing one of these source FBXs. The importer configures them as Unity Humanoid models, checks their Avatar, adds a batting grip socket to the mapped right hand and writes reusable prefabs under `Assets/_Cricket/Prefabs/Players`. The eight identity profiles map to the three role models until additional unique licensed models are supplied.

The imported FBXs replace the primitive body proxies with skinned humanoid anatomy, modeled faces and hands, and a 65-bone rig. The prefab builder adds a separate helmet shell, grille, padding and chin straps, batting pads, and padded batting gloves as independent meshes attached to the mapped head, hand and lower-leg bones. The batting scene applies a procedural two-hand ready pose and attaches the existing gameplay bat to the imported rig. The shot system still uses a simple procedural action unless a supplied Animator Controller provides cricket action triggers; it is not a polished motion-capture animation set.

## Profiles and team kits

Open **Tools > Cricket Arena > Create Player Appearance Catalog** in the Unity Editor to create two fictional team kits and eight player identity profiles. The profiles are saved under `Assets/_Cricket/Config/Players`; kits are under `Assets/_Cricket/Config/Teams`.

Each team asset stores jersey, sleeve, trouser, helmet, glove and shoe colors, plus a generated jersey pattern texture. Each player profile stores a fictional name and number, role, height, build, skin and hair colors, kit reference and optional humanoid model prefab. Existing profile edits and model assignments are preserved when the catalog is checked again.

## Importing a real player

1. Add an original or properly licensed, game-ready human FBX under `Assets/_Cricket/Art/Characters/Players`.
2. Use **Tools > Cricket Arena > Build Humanoid Player Prefabs** or set the FBX Rig tab to **Humanoid**, create its Avatar, and confirm Unity reports the required human bones as valid. Set the model's measured source height in its player appearance profile.
3. Include weighted body geometry, face, hair, separate uniform/equipment meshes and PBR textures. Use renderer or material names such as `Skin`, `Hair`, `Jersey`, `Sleeve`, `Trouser`, `Helmet`, `Glove`, `Pad` and `Shoe` so profile tinting can target them.
4. For batting roles, add a `BatGripSocket` transform to the rigged prefab at the bat handle position. Author finger curves and a hand pose or animation that closes both hands around the handle. The current scene pose solves both wrists to the handle; the imported finger bones and separate padded glove meshes remain available for an authored grip animation. If this socket or a valid Humanoid Avatar is missing, the importer leaves the gameplay proxy active rather than showing a detached bat or unrigged replacement.
5. To show configurable team marks and player identity on a supplied uniform, add positioned `JerseyCrestSocket`, `JerseyNumberFront`, `JerseyNumberBack` and `PlayerNameBack` transforms to the model. The appearance applier fills those markers from the profile and kit data. Optional `HelmetRoot`, `WicketkeepingGloveRoot` and `WicketkeepingPadRoot` objects follow the player's equipment settings.
6. Assign the prefab to the profile's **Humanoid Model Prefab** field. The default world-space offset assumes a ground-origin model about 1.8 m tall and a player root positioned at torso height; adjust the profile offset and source height for other assets.
7. An Animator Controller may use the `CricketShot` and `CricketDelivery` triggers. Without those triggers, the existing procedural action layer remains available. Keep the model's forward direction and grip socket consistent with the batter's mirrored visual orientation.

The MakeHuman Community describes its bundled graphical assets as CC0; independently verify the license of every external character, clothing, texture and animation asset before adding it. See the [MakeHuman asset license](https://static.makehumancommunity.org/about/license.html).

## Remaining validation

Unity must report a valid Humanoid Avatar for all three imported models. Inspect the resulting models from front, side and back, then check face, hands, clothing, shoes and equipment close up. Confirm the two wrist targets remain aligned to the bat grip during idle and after shot actions. The stadium and gameplay scenes are separate from the model prefab workflow and should remain unchanged when character assets are rebuilt.
