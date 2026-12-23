import math,subprocess,struct,os
def squircle(c,r,n=5,steps=180):
    p=[]
    for i in range(steps):
        t=2*math.pi*i/steps; a,b=math.cos(t),math.sin(t)
        p.append(f"{c+r*math.copysign(abs(a)**(2/n),a):.2f},{c+r*math.copysign(abs(b)**(2/n),b):.2f}")
    return "M"+"L".join(p)+"Z"
TILE=squircle(128,118)
def star(cx,cy,R,k=.16,tip=7):
    # 四角星，尖端做圆，避免小尺寸发虚
    q=k*R; return (f'<path d="M{cx},{cy-R}C{cx+q},{cy-q*1.6} {cx+q*1.6},{cy-q} {cx+R},{cy}C{cx+q*1.6},{cy+q} {cx+q},{cy+q*1.6} {cx},{cy+R}'
      f'C{cx-q},{cy+q*1.6} {cx-q*1.6},{cy+q} {cx-R},{cy}C{cx-q*1.6},{cy-q} {cx-q},{cy-q*1.6} {cx},{cy-R}Z" stroke-width="{tip*2}" stroke-linejoin="round"/>')
# 每个图标 = 半透明后层 back + 实心前层 front + 用底色挖出的细节 cut
I={
'game':dict(c=('#9A7BFF','#5B30DC'),ink='#5A34D6',
  back='<path d="M170 84c30 0 43 28 48 62 4 27-7 42-23 42-15 0-24-12-34-28l-8-12h-50V84z" stroke-width="0"/>',
  front='<path d="M86 84c-30 0-43 28-48 62-4 27 7 42 23 42 15 0 24-12 34-28l8-12h14a32 32 0 0 0 0-64z" stroke-width="0"/>',
  cut='<path d="M90 99v34M73 116h34" stroke-width="14" stroke-linecap="round" fill="none"/>', cut2='<circle cx="186" cy="117" r="12"/>'),
'ai':dict(c=('#FF9A62','#E93A78'),ink='#E0406F',
  back='<circle cx="108" cy="148" r="62" stroke-width="0"/>', front=star(154,102,64)),
'work':dict(c=('#4FA3FF','#1557D6'),ink='#1C5FDA',
  back='<path d="M46 118h164v56a26 26 0 0 1-26 26H72a26 26 0 0 1-26-26z" stroke-width="0"/><path d="M98 88V78a16 16 0 0 1 16-16h28a16 16 0 0 1 16 16v10" fill="none" stroke-width="16" stroke-linecap="round" class="k"/>',
  front='<path d="M72 84h112a26 26 0 0 1 26 26v18c0 14-9 22-22 24-40 7-80 7-120 0-13-2-22-10-22-24v-18a26 26 0 0 1 26-26z" stroke-width="0"/>',
  cut='<rect x="112" y="138" width="32" height="32" rx="11" stroke-width="0" class="f"/>'),
'social':dict(c=('#4FD37A','#0E8F4C'),ink='#14924F',
  back='<path d="M104 52c36 0 64 23 64 53s-28 53-64 53c-7 0-13-1-19-2l-26 14c-4 2-7-1-6-5l5-22c-12-10-18-23-18-38 0-30 28-53 64-53z" stroke-width="0"/>',
  front='<path d="M158 98c33 0 58 21 58 49 0 14-6 26-16 35l5 20c1 4-3 7-6 5l-24-12c-6 1-11 1-17 1-33 0-58-21-58-49s25-49 58-49z" stroke-width="0"/>'),
'other':dict(c=('#8D9BB4','#465269'),ink='#4B576F',
  back='<circle cx="88" cy="98" r="40" stroke-width="0"/><path d="M172 66l31 54h-62z" stroke-width="18" stroke-linejoin="round"/>',
  front='<rect x="82" y="112" width="92" height="92" rx="27" stroke-width="0"/>'),
}
def svg(n,small):
    d=I[n]; a,b=d['c']; bo=.72 if small else .58; sc=1.1 if small else 1.0
    fx='' if small else f'''<clipPath id="bk">{d['back']}</clipPath><filter id="s" x="-30%" y="-30%" width="160%" height="160%"><feGaussianBlur stdDeviation="7"/></filter>
<linearGradient id="e" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#fff" stop-opacity=".55"/><stop offset=".35" stop-color="#fff" stop-opacity=".06"/><stop offset="1" stop-color="#fff" stop-opacity=".16"/></linearGradient>'''
    shade='' if small else f'<g filter="url(#s)" transform="translate(0,5)" opacity=".38" fill="{d["ink"]}" stroke="{d["ink"]}">{d["front"]}</g>'
    edge='' if small else f'<path d="{squircle(128,116.8)}" fill="none" stroke="url(#e)" stroke-width="2.4"/>'
    back=d['back'].replace('fill="none"','fill="none"')
    cut=''
    if 'cut' in d: cut+=f'<g stroke="{d["ink"]}" fill="{d["ink"]}">{d["cut"]}</g>'
    if 'cut2' in d: cut+=f'<g fill="{d["ink"]}">{d["cut2"]}</g>'
    return f'''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 256 256"><defs><linearGradient id="g" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="{a}"/><stop offset="1" stop-color="{b}"/></linearGradient>{fx}</defs>
<path d="{TILE}" fill="url(#g)"/>{edge}<g transform="translate(128,128) scale({sc}) translate(-128,-128)"><g fill="#fff" stroke="#fff" opacity="{bo}">{back}</g>{shade}<g fill="#fff" stroke="#fff">{d['front']}</g>{cut}</g></svg>'''
def app(small):
    # 软件自己的标志：三张分类色的卡片插在一个毛玻璃口袋里
    cards=lambda:'<rect x="50" y="70" width="78" height="110" rx="19" fill="#7A52F0" transform="rotate(-11 89 125)"/><rect x="128" y="70" width="78" height="110" rx="19" fill="#1FB262" transform="rotate(11 167 125)"/><rect x="87" y="46" width="82" height="124" rx="20" fill="#FF6467"/>'
    pk='M70 112C108 122 148 122 186 112a24 24 0 0 1 30 23v43a30 30 0 0 1-30 30H70a30 30 0 0 1-30-30v-43a24 24 0 0 1 30-23z'
    sd=5 if small else 9
    return f'''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 256 256"><defs><linearGradient id="g" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#FFFFFF"/><stop offset="1" stop-color="#D5DDEB"/></linearGradient>
<clipPath id="p"><path d="{pk}"/></clipPath><filter id="s" x="-30%" y="-30%" width="160%" height="160%"><feGaussianBlur stdDeviation="{sd}"/></filter>
<linearGradient id="w" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#3D86FF" stop-opacity=".5"/><stop offset="1" stop-color="#1657E0" stop-opacity=".94"/></linearGradient>
<linearGradient id="e" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#fff" stop-opacity=".5"/><stop offset=".35" stop-color="#fff" stop-opacity=".05"/><stop offset="1" stop-color="#fff" stop-opacity=".15"/></linearGradient></defs>
<path d="{TILE}" fill="url(#g)"/><path d="{squircle(128,116)}" fill="none" stroke="#8C9AB5" stroke-opacity=".55" stroke-width="{7 if small else 3}"/>
<g transform="translate(128,128) scale({1.08 if small else 1}) translate(-128,-128)">{cards()}<g clip-path="url(#p)"><rect width="256" height="256" fill="#EEF2F8"/><g filter="url(#s)">{cards()}</g><path d="{pk}" fill="url(#w)"/></g>
{'' if small else f'<path d="{pk}" fill="none" stroke="#fff" stroke-opacity=".75" stroke-width="2.5"/>'}</g></svg>'''
S=[16,20,24,30,32,36,40,48,60,64,72,96,128,256]
os.makedirs('out',exist_ok=True)
for n in list(I)+['app']:
    f=app if n=='app' else (lambda s,n=n:svg(n,s))
    open(f'out/{n}.svg','w').write(f(False)); open(f'out/{n}-small.svg','w').write(f(True)); P=[]
    for s in S:
        P.append(subprocess.run(['rsvg-convert','-w',str(s),'-h',str(s),f'out/{n}{"-small" if s<=40 else ""}.svg'],capture_output=True,check=True).stdout)
    o=6+16*len(S); h=struct.pack('<HHH',0,1,len(S))
    for s,p in zip(S,P):
        h+=struct.pack('<BBBBHHII',s%256,s%256,0,0,1,32,len(p),o); o+=len(p); open(f'out/{n}_{s}.png','wb').write(p)
    open(f'out/{n}.ico','wb').write(h+b''.join(P))
