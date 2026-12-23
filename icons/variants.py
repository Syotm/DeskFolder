import subprocess,struct,os,re
from draw import I,squircle,TILE,S
N=['game','ai','work','social','other']
HUE={'game':('#A88BFF','#6A3DF0'),'ai':('#FFA066','#F0437F'),'work':('#5FB0FF','#1E66EA'),'social':('#5FE08A','#14A356'),'other':('#B4C0D6','#7383A0')}
DEEP={'game':('#8A63FF','#5227D6'),'ai':('#FF8748','#E22E70'),'work':('#3B95FF','#1150CC'),'social':('#34C46B','#0B8344'),'other':('#7E8CA6','#47536B')}
def lg(i,a,b,y0=40,y1=216): return f'<linearGradient id="{i}" gradientUnits="userSpaceOnUse" x1="0" y1="{y0}" x2="0" y2="{y1}"><stop offset="0" stop-color="{a}"/><stop offset="1" stop-color="{b}"/></linearGradient>'
EDGE='<linearGradient id="e" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#fff" stop-opacity=".5"/><stop offset=".35" stop-color="#fff" stop-opacity=".07"/><stop offset="1" stop-color="#fff" stop-opacity=".16"/></linearGradient>'
BLUR=lambda i,s:f'<filter id="{i}" x="-40%" y="-40%" width="180%" height="180%"><feGaussianBlur stdDeviation="{s}"/></filter>'
def glyph(n,paint,ink,bo,small,shade,sc=1,tx=0,ty=0):
    d=I[n]; cut=''
    if 'cut' in d: cut+=f'<g stroke="{ink}" fill="{ink}">{d["cut"]}</g>'
    if 'cut2' in d: cut+=f'<g fill="{ink}">{d["cut2"]}</g>'
    sh='' if small else f'<g filter="url(#s)" transform="translate(0,5)" opacity=".35" fill="{shade}" stroke="{shade}">{d["front"]}</g>'
    return f'<g transform="translate({128+tx},{128+ty}) scale({sc}) translate(-128,-128)"><g fill="{paint}" stroke="{paint}" opacity="{bo}">{d["back"]}</g>{sh}<g fill="{paint}" stroke="{paint}">{d["front"]}</g>{cut}</g>'
def wrap(defs,body): return f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 256 256"><defs>{defs}</defs>{body}</svg>'
def cards(k=1): return '<rect x="50" y="70" width="78" height="110" rx="19" fill="#7A52F0" transform="rotate(-11 89 125)"/><rect x="128" y="70" width="78" height="110" rx="19" fill="#1FB262" transform="rotate(11 167 125)"/><rect x="87" y="46" width="82" height="124" rx="20" fill="#FF6467"/>'
PK='M70 112C108 122 148 122 186 112a24 24 0 0 1 30 23v43a30 30 0 0 1-30 30H70a30 30 0 0 1-30-30v-43a24 24 0 0 1 30-23z'
def pocket(small,base,a,b,oa,ob,sc=1,ty=0):
    d=f'<clipPath id="p"><path d="{PK}"/></clipPath>{BLUR("q",5 if small else 9)}<linearGradient id="w" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="{a}" stop-opacity="{oa}"/><stop offset="1" stop-color="{b}" stop-opacity="{ob}"/></linearGradient>'
    line='' if small else f'<path d="{PK}" fill="none" stroke="#fff" stroke-opacity=".7" stroke-width="2.5"/>'
    return d,f'<g transform="translate(128,{128+ty}) scale({sc}) translate(-128,-128)">{cards()}<g clip-path="url(#p)"><rect width="256" height="256" fill="{base}"/><g filter="url(#q)">{cards()}</g><path d="{PK}" fill="url(#w)"/></g>{line}</g>'
# B 暗夜：深色玻璃底，图形发彩色
def B(n,small):
    defs=lg('g','#3B404D','#171A21',10,246)+EDGE+BLUR('s',7); tile=f'<path d="{TILE}" fill="url(#g)"/><path d="{squircle(128,115.5 if small else 116.8)}" fill="none" stroke="url(#e)" stroke-width="{6 if small else 2.6}"/>'
    if n=='app': d,b=pocket(small,'#20242E','#FFFFFF','#FFFFFF',.2,.42,1.06 if small else 1); return wrap(defs+d,tile+b)
    a,b=HUE[n]; return wrap(defs+lg('c',a,b),tile+glyph(n,'url(#c)','#20242D',.62 if small else .5,small,'#000',1.12 if small else 1.02))
# C 白瓷：白底，图形上色
def C(n,small):
    defs=lg('g','#FFFFFF','#DCE3EE',10,246)+BLUR('s',7); tile=f'<path d="{TILE}" fill="url(#g)"/><path d="{squircle(128,116)}" fill="none" stroke="#8C9AB5" stroke-opacity=".55" stroke-width="{7 if small else 3}"/>'
    if n=='app': d,b=pocket(small,'#EEF2F8','#3D86FF','#1657E0',.5,.94,1.08 if small else 1); return wrap(defs+d,tile+b)
    a,b=DEEP[n]; return wrap(defs+lg('c',a,b),tile+glyph(n,'url(#c)','#FFFFFF',.55 if small else .42,small,b,1.12 if small else 1.02))
# D 文件夹：没有方形底，本体就是一个半透明文件夹
FB='M36 62a24 24 0 0 1 24-24h40c8 0 14 3 19 9l9 11h68a24 24 0 0 1 24 24v110H36z'
FF='M48 88h160a28 28 0 0 1 28 28v74a30 30 0 0 1-30 30H50a30 30 0 0 1-30-30v-74a28 28 0 0 1 28-28z'
# 小尺寸专用：正面更高、去掉里面的纸，图案放大
FBs='M26 56a26 26 0 0 1 26-26h48c9 0 16 4 21 11l9 13h74a26 26 0 0 1 26 26v90H26z'
FFs='M42 74h172a30 30 0 0 1 30 30v92a32 32 0 0 1-32 32H44a32 32 0 0 1-32-32v-92a30 30 0 0 1 30-30z'
def D(n,small):
    if n=='app': d,b=pocket(small,'#EAF0FB','#5B9BFF','#1657E0',.55,.95,1.27,-3); return wrap(d,b)
    a,b=DEEP[n]
    if small: return wrap(lg('k',b,b)+lg('c',a,b,74,228),f'<path d="{FBs}" fill="url(#k)"/><path d="{FFs}" fill="url(#c)"/>'+glyph(n,'#fff',b,.7,True,b,.8,0,22))
    defs=lg('k',b,b)+lg('c',a,b,88,220)+BLUR('s',6)+BLUR('t',7)+EDGE
    paper='<rect x="58" y="66" width="140" height="80" rx="14" fill="#fff" opacity=".85"/>'
    line='' if small else f'<path d="{FF}" fill="none" stroke="url(#e)" stroke-width="3"/>'
    sh='' if small else f'<g filter="url(#t)" opacity=".35"><path d="{FF}" fill="#000" transform="translate(0,-4)"/></g>'
    return wrap(defs+f'<clipPath id="fb"><path d="{FB}"/></clipPath>',f'<path d="{FB}" fill="url(#k)"/>{paper}<g clip-path="url(#fb)">{sh}</g><path d="{FF}" fill="url(#c)"/>{line}'+glyph(n,'#fff',b,.72 if small else .6,small,b,.74 if small else .66,0,26))
if __name__=='__main__':
    for v,f in (('B',B),('C',C),('D',D)):
        os.makedirs(f'v{v}',exist_ok=True)
        for n in N+['app']:
            open(f'v{v}/{n}.svg','w').write(f(n,False)); open(f'v{v}/{n}-small.svg','w').write(f(n,True)); P=[]
            for s in S:
                p=subprocess.run(['rsvg-convert','-w',str(s),'-h',str(s),f'v{v}/{n}{"-small" if s<=40 else ""}.svg'],capture_output=True,check=True).stdout; P.append(p); open(f'v{v}/{n}_{s}.png','wb').write(p)
            o=6+16*len(S); h=struct.pack('<HHH',0,1,len(S))
            for s,p in zip(S,P): h+=struct.pack('<BBBBHHII',s%256,s%256,0,0,1,32,len(p),o); o+=len(p)
            open(f'v{v}/{n}.ico','wb').write(h+b''.join(P))
