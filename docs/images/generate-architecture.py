import sys
"""Draws docs/images/architecture-{light,dark}.svg, the diagram at the top of the README. Run: python3 docs/images/generate-architecture.py"""
import os
out=os.path.dirname(os.path.abspath(__file__))
themes={
 'light':dict(fg='#1f2328',fill='#f6f8fa',muted='#59636e',bg='#ffffff'),
 'dark': dict(fg='#e6edf3',fill='#161b22',muted='#9198a1',bg='#0d1117'),
}
def svg(t):
    c=themes[t]
    W,H=1080,290
    s=[f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 {W} {H}" width="{W}" height="{H}" font-family="-apple-system,BlinkMacSystemFont,Segoe UI,Helvetica,Arial,sans-serif" font-size="15">',
       '<defs>',
       f'<marker id="a" viewBox="0 0 10 10" refX="9" refY="5" markerWidth="8" markerHeight="8" orient="auto-start-reverse"><path d="M0,0 L10,5 L0,10 z" fill="{c["fg"]}"/></marker>',
       f'<marker id="m" viewBox="0 0 10 10" refX="9" refY="5" markerWidth="8" markerHeight="8" orient="auto-start-reverse"><path d="M0,0 L10,5 L0,10 z" fill="{c["muted"]}"/></marker>',
       '</defs>']
    def box(x,y,w,h,lines,rx=8,bold=True):
        s.append(f'<rect x="{x}" y="{y}" width="{w}" height="{h}" rx="{rx}" fill="{c["fill"]}" stroke="{c["fg"]}" stroke-width="1.5"/>')
        text(x+w/2,y+h/2,lines,c['fg'],weight='600' if bold else None)
    def text(x,y,lines,color,weight=None,size=None,anchor='middle'):
        n=len(lines); lh=19 if not size else size+4
        for i,l in enumerate(lines):
            yy=y+(i-(n-1)/2)*lh
            w=f' font-weight="{weight}"' if weight else ''
            sz=f' font-size="{size}"' if size else ''
            s.append(f'<text x="{x}" y="{yy:.1f}" text-anchor="{anchor}" dominant-baseline="central" fill="{color}"{w}{sz}>{l}</text>')
    def line(pts,dashed=False):
        col=c['muted'] if dashed else c['fg']; mk='m' if dashed else 'a'
        d=' '.join(('M' if i==0 else 'L')+f'{x},{y}' for i,(x,y) in enumerate(pts))
        da=' stroke-dasharray="6 5"' if dashed else ''
        s.append(f'<path d="{d}" fill="none" stroke="{col}" stroke-width="1.5"{da} marker-end="url(#{mk})"/>')
    def label(x,y,lines,dashed=False):
        text(x,y,lines,c['muted'] if dashed else c['fg'],size=13)
    # nodes, top row y 40..110
    box(20,40,170,70,['Performance tester'])
    box(380,40,140,70,['RabbitMQ'],rx=35)
    box(710,40,150,70,['Reference service','(one of 19)'])
    # cylinder db
    x,y,w,h=950,35,110,80
    s.append(f'<path d="M{x},{y+10} v{h-20} a{w/2},10 0 0 0 {w},0 v-{h-20}" fill="{c["fill"]}" stroke="{c["fg"]}" stroke-width="1.5"/>')
    s.append(f'<ellipse cx="{x+w/2}" cy="{y+10}" rx="{w/2}" ry="10" fill="{c["fill"]}" stroke="{c["fg"]}" stroke-width="1.5"/>')
    text(x+w/2,y+h/2+6,['PostgreSQL'],c['fg'],weight='600')
    box(20,210,170,60,['k6'])
    # tester <-> rabbit
    line([(190,60),(378,60)]); label(285,32,['N × instrument.status.changed'])
    line([(380,92),(192,92)],True); label(285,116,['counted'],True)
    # rabbit <-> service
    line([(520,60),(708,60)]); label(615,32,['prefetch 50'])
    line([(710,92),(522,92)],True); label(615,116,['N × instrumentstatus.kpi.updated'],True)
    # service -> db
    line([(860,75),(948,75)]); label(905,105,['one INSERT','per event'])
    # tester -> k6
    line([(105,110),(105,208)]); label(150,160,['runs'])
    # k6 -> service
    line([(190,240),(785,240),(785,112)]); label(490,224,['GET /kpi'])
    s.append('</svg>')
    return '\n'.join(s)+'\n'
for t in themes:
    open(f'{out}/architecture-{t}.svg','w').write(svg(t))
