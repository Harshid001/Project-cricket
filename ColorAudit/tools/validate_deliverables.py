import os, re, sys, json
OUT = r"D:\NewVolumeE\Cricket game Project\ColorAudit"
from html.parser import HTMLParser
class P(HTMLParser):
    def __init__(self):
        super().__init__(); self.ids=[]; self.classes={}; self.errors=[]
    def handle_starttag(self, tag, attrs):
        d=dict(attrs)
        if 'id' in d: self.ids.append(d['id'])
        if 'class' in d:
            for c in d['class'].split(): self.classes[c]=self.classes.get(c,0)+1
p=P()
txt=open(os.path.join(OUT,'Deliverable_2_Visual_Color_Reference.html'),encoding='utf-8').read()
p.feed(txt)
print('HTML ids:', [i for i in p.ids if i.startswith('sec-') or i in ('presets','textures')])
print('HTML swatches:', p.classes.get('swatch'), 'presets:', p.classes.get('preset'), 'texcards:', p.classes.get('texcard'))

def check_md(fn):
    lines=open(os.path.join(OUT,fn),encoding='utf-8').read().splitlines()
    issues=[]; in_code=False
    i=0
    while i < len(lines):
        ln=lines[i]
        if ln.strip().startswith('```'):
            in_code = not in_code; i+=1; continue
        if not in_code and ln.startswith('|') and i+1 < len(lines) and re.match(r'^\|[\s\-:|]+\|$', lines[i+1].strip()):
            ncol = ln.count('|')
            j = i+2
            while j < len(lines) and lines[j].startswith('|'):
                if lines[j].count('|') != ncol:
                    issues.append((j+1, lines[j].count('|'), ncol, lines[j][:90]))
                j += 1
            i = j
        else:
            i += 1
    return len(lines), issues
for fn in ['README.md','Deliverable_1_Complete_Palette_Report.md','Deliverable_3_Source_Mapping.md','Deliverable_4_Color_Architecture.md','Deliverable_5_Dynamic_Color_Report.md','Deliverable_6_Missing_or_Unresolved_Colors.md']:
    n, iss = check_md(fn)
    print(fn, 'lines', n, 'table issues', len(iss))
    for x in iss[:8]: print('   line', x[0], 'pipes', x[1], 'expected', x[2], repr(x[3].encode('ascii', 'replace').decode()))

# canonical integrity checks
inv=json.load(open(os.path.join(OUT,'data','color_inventory.json'),encoding='utf-8'))
bad=0
for e in inv:
    r,g,b=e['rgb']
    if '#%02X%02X%02X'%(r,g,b) != e['hex']: bad+=1
    if not (0<=r<=255 and 0<=g<=255 and 0<=b<=255): bad+=1
print('inventory rows', len(inv), 'hex/rgb mismatches', bad)
