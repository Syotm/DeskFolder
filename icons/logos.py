# 软件标志（标签夹，存成 app.ico）和总按钮可选的另外九个图标，按 Windows 应用图标规范画：48 格、正面、没有底板、外圆角 2 起、渐变 120 度、层间阴影只落在下面那层上
# 用法：python3 logos.py 输出文件夹
import subprocess,struct,os,sys
def R(x,y,w,h,r,rb=None):
    a=r; b=r if rb is None else rb
    return f'M{x+a},{y}H{x+w-a}A{a},{a} 0 0 1 {x+w},{y+a}V{y+h-b}A{b},{b} 0 0 1 {x+w-b},{y+h}H{x+b}A{b},{b} 0 0 1 {x},{y+h-b}V{y+a}A{a},{a} 0 0 1 {x+a},{y}Z'
def C(x,y,r): return f'M{x-r},{y}A{r},{r} 0 1 1 {x+r},{y}A{r},{r} 0 1 1 {x-r},{y}Z'
class S:
    def __init__(s,small): s.small=small; s.d=[]; s.b=[]; s.n=0
    def g(s,a,b,x1=.2,y1=0,x2=.8,y2=1):
        s.n+=1; s.d.append(f'<linearGradient id="g{s.n}" x1="{x1}" y1="{y1}" x2="{x2}" y2="{y2}"><stop stop-color="{a}"/><stop offset="1" stop-color="{b}"/></linearGradient>'); return f'url(#g{s.n})'
    def p(s,d,fill,under=None,t='',o=1,dy=.8,blur=1.3,sh=.38):
        # under：阴影只落在这些形状上
        if under and not s.small:
            s.n+=1; s.d.append(f'<clipPath id="c{s.n}"><path d="{under}"/></clipPath>')
            s.b.append(f'<g clip-path="url(#c{s.n})"><g filter="url(#f{int(blur*10)})" opacity="{sh}"><path d="{d}" transform="translate(0 {dy}) {t}" fill="#06122E"/></g></g>')
            f=f'<filter id="f{int(blur*10)}" x="-50%" y="-50%" width="200%" height="200%"><feGaussianBlur stdDeviation="{blur}"/></filter>'
            if f not in s.d: s.d.append(f)
        s.b.append(f'<path d="{d}" fill="{fill}"'+(f' transform="{t}"' if t else '')+(f' opacity="{o}"' if o<1 else '')+'/>')
    def rim(s,d,o=.45,t=''):
        if not s.small: s.b.append(f'<path d="{d}" fill="none" stroke="#fff" stroke-opacity="{o}" stroke-width=".5" transform="{t}"/>')
    def out(s): return f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 48 48"><defs>{"".join(s.d)}</defs>{"".join(s.b)}</svg>'
FB='M4,12a4,4 0 0 1 4,-4h9.2a4,4 0 0 1 2.8,1.2l2.6,2.6a4,4 0 0 0 2.8,1.2H40a4,4 0 0 1 4,4V37a4,4 0 0 1 -4,4H8a4,4 0 0 1 -4,-4Z'
def pocket(s):   # 1 文件夹里插着三张卡片
    s.p(FB,s.g('#3B6FE0','#1E3FA8'))
    for d,a,b in ((R(9,11,13,20,2),'#FFB65C','#F0742E'),(R(26,11,13,20,2),'#5FE0B8','#12A583'),(R(17,7,14,24,2),'#FF8FB8','#DD3C82')): s.p(d,s.g(a,b),FB)
    F='M4,24a3.5,3.5 0 0 1 3.5,-3.5H16a5,5 0 0 1 3.2,1.2l1.3,1.1A5,5 0 0 0 23.7,24H40.5A3.5,3.5 0 0 1 44,27.5V37a4,4 0 0 1 -4,4H8a4,4 0 0 1 -4,-4Z'
    s.p(F,s.g('#7DB4FF','#2C6BEB'),FB+R(9,11,13,20,2)+R(26,11,13,20,2)+R(17,7,14,24,2)); s.rim('M4.6,24.5a3,3 0 0 1 3,-3.4H16a4.6,4.6 0 0 1 2.9,1.1l1.3,1.1a5.4,5.4 0 0 0 3.5,1.3H40.4a3,3 0 0 1 3,3')
def drawer(s):   # 2 两层抽屉，上面一层拉开
    B=R(6,5,36,38,4); s.p(B,s.g('#2A6FD6','#143E93'))
    a=R(10,9,28,12.5,2.5); s.p(a,s.g('#0F2F73','#17418F'))
    for d,c,e in ((R(13,6.5 if s.small else 7,6.6,14,1.6),'#FFC56B','#F28A2E'),(R(20.7,9,6.6,12,1.6),'#74E6C0','#19AF8B'),(R(28.4,7,6.6,14,1.6),'#FF9CC0','#E04A8C')): s.p(d,s.g(c,e),a)
    f=R(4,18,40,13,3); s.p(f,s.g('#8CC4FF','#3A82F2'),B); s.rim(R(4.4,18.4,39.2,12.2,2.7)); s.p(R(18,22.6,12,3.6,1.8),'#fff')
    f=R(9,34,30,6.4,2); s.p(f,s.g('#4E93F2','#2F6FDB'),B); 
    if not s.small: s.p(R(20,36.2,8,2,1),'#CFE4FF')
def stack(s):    # 3 三张叠在一起的玻璃片
    L=[(R(16,5,27,27,4.5),'#67E3C6','#0FA08C'),(R(10.5,10.5,27,27,4.5),'#6FB6FF','#2A6BE8'),(R(5,16,27,27,4.5),'#B79BFF','#6A3FE0')]
    u=''
    for d,a,b in L: s.p(d,s.g(a,b),u or None,sh=.5); s.rim(d,.35); u+=d
    for x,y in ((11,22),(20,22),(11,31),(20,31)): s.p(R(x,y,6,6,1.6),'#fff',o=.95 if (x,y)==(11,22) else .62)
def tiles(s):    # 4 四个格子收成一组，其中一个是圆的
    s.p(R(5,5,17.5,17.5,4),s.g('#5EA8FF','#1F62E0')); s.p(C(34.2,13.8,8.9),s.g('#FFB463','#F06A2A')); s.p(R(5,25.5,17.5,17.5,4),s.g('#5FE3BE','#0F9F80')); s.p(R(25.5,25.5,17.5,17.5,4),s.g('#B99CFF','#6B3FE2'))
def popup(s):    # 5 从任务栏弹出来的窗口：就是这个软件的样子
    P='M8,5H40a4,4 0 0 1 4,4V29a4,4 0 0 1 -4,4H28.5L25.4,36.4a2,2 0 0 1 -2.8,0L19.5,33H8a4,4 0 0 1 -4,-4V9a4,4 0 0 1 4,-4Z'
    b=R(4,38,40,6,3); s.p(b,s.g('#4F86EE','#2A55BE')); s.p(R(20,39.6,8,2.8,1.4),'#fff'); s.p(P,s.g('#79B8FF','#2763E6'),b); s.rim(P,.35)
    for x,a,c in ((9,'#FFC56B','#F28A2E'),(20,'#7CEBC7','#16AE8A'),(31,'#FFA3C6','#E34B8E')): s.p(R(x,10,8,8,2.2),s.g(a,c),P,sh=.3)
    s.p(R(9,22.5,30,6,3),'#0F3B9C',o=.55); s.p(R(9,22.5,13,6,3),'#fff')
def tabs(s):     # 6 三个彩色标签的文件夹
    T=lambda x,y,w:f'M{x},{y+3}a3,3 0 0 1 3,-3H{x+w-3}a3,3 0 0 1 3,3V40H{x}Z'
    L=[(T(27,6,16),'#FF9CC0','#DC3F86',5),(T(16,9.5,17,),'#FFC56B','#EE7D2A',5),(T(5,13,17),'#62DDBB','#109C80',5)]; u=''
    for k,(d,a,b,_) in enumerate(L):
        body=[R(5,13,38,29,3),R(5,16.5,38,25.5,3),R(5,20,38,22,3)][k]; s.p(d+body,s.g(a,b),u or None); u+=d+body
    F=R(4,24,40,19,4); s.p(F,s.g('#7DB4FF','#2A67E8'),u); s.rim(R(4.3,24.3,39.4,18.4,3.7)); s.p(R(10,31.5,14 if not s.small else 18,4,2),'#fff',o=.95)
def tray(s):     # 7 收纳盒，里面放着三样东西
    I=R(6,16,36,24,4); s.p(I,s.g('#17408F','#0D2A66'))
    s.p(R(9,9,13,20,3),s.g('#B79BFF','#6C41E2')); s.p(C(32.2,15.6,7.8),s.g('#FFC064','#F07A2A')); 
    s.p('M19.4,29L24.6,17.4a2,2 0 0 1 3.6,0L33.4,29Z',s.g('#74E8C3','#12A382'),R(9,9,13,20,3)+C(32.2,15.6,7.8))
    F='M4,28a3,3 0 0 1 3,-3H15.2a2.6,2.6 0 0 1 2.4,1.7l.3,.9A2.6,2.6 0 0 0 20.3,29.3H27.7a2.6,2.6 0 0 0 2.4,-1.7l.3,-.9A2.6,2.6 0 0 1 32.8,25H41a3,3 0 0 1 3,3V38a5,5 0 0 1 -5,5H9a5,5 0 0 1 -5,-5Z'
    s.p(F,s.g('#7FBBFF','#2966E6'),I+R(9,9,13,20,3)+C(32.2,15.6,7.8)+R(19,15,15,14,1)); s.rim(F,.35)
def fan(s):      # 8 像手牌一样展开的卡片
    d=R(14,8,20,31,3.5); u=''
    L=[('rotate(-24 24 45)','#62DDBB','#0F9B7F'),('rotate(24 24 45)','#FFBE66','#EE742A'),('','#86B9FF','#2A63E6')]
    for t,a,b in L: s.p(d,s.g(a,b),None if not u else d,t=t,sh=.5); u='1'
    s.rim(d,.4)
    if s.small: s.p(C(24,22,5),'#fff')
    else: s.p(R(18.3,14,5.2,5.2,1.4)+R(24.6,14,5.2,5.2,1.4)+R(18.3,20.3,5.2,5.2,1.4)+R(24.6,20.3,5.2,5.2,1.4),'#fff',o=.95)
def desk(s):     # 9 干净的桌面，东西都收在底下一条里
    s.p('M19,34H29L30.5,41H33a1.6,1.6 0 0 1 0,3.2H15a1.6,1.6 0 0 1 0,-3.2H17.5Z',s.g('#86A4E4','#4465B4')); M=R(3,5,42,31,4); s.p(M,s.g('#3F6BCB','#213F8E'),'M19,34H29L30.5,41H17.5Z')
    W=R(5.5,7.5,37,26,2.2); s.p(W,s.g('#8FD0FF','#3C7CF0')); s.n+=1; k=s.n; s.d.append(f'<clipPath id="w{k}"><path d="{W}"/></clipPath>')
    s.b.append(f'<g clip-path="url(#w{k})"><path d="M5,27C12,18 19,18 25,24S38,29 44,20V34H5Z" fill="{s.g("#7A6BFF","#4B35D6")}"/></g>'); s.p(C(34.5,14.2,3.2),'#fff',o=.9)
    D=R(12,24.8,24,6.6,3.3); s.p(D,'#fff',W); 
    for x,c in ((17,'#F07A2A'),(24,'#12A382'),(31,'#E0478C')): s.p(C(x,28.1,2.05),c)
def rack(s):     # 10 竖着插好的文件架
    L=[(R(8,8,8.4,30,2),'#FFBE66','#EE742A',''),(R(16.8,4,8.4,34,2),'#8CC0FF','#2C68E8',''),(R(25.6,10,8.4,28,2),'#66E0BE','#109C80',''),(R(33.5,7.2,8,30,2),'#C0A5FF','#6D42E2','rotate(9 37.5 38)')]
    u=''
    for d,a,b,t in L: s.p(d,s.g(a,b),u or None,t=t,sh=.3); u+=d
    if not s.small:
        for x,y in ((10.4,13),(19.2,9),(28,15)): s.p(R(x,y,3.6,1.6,.8),'#fff',o=.85)
    F='M4,30a3,3 0 0 1 6,0v1.5a2.5,2.5 0 0 0 2.5,2.5H35.5A2.5,2.5 0 0 0 38,31.5V30a3,3 0 0 1 6,0V39a5,5 0 0 1 -5,5H9a5,5 0 0 1 -5,-5Z'
    s.p(F,s.g('#5C93F5','#2A56C4'),u+R(33,10,10,30,2)); s.rim(F,.25)
ALL=[('pocket','卡片夹','Cards',pocket),('drawer','抽屉','Drawers',drawer),('stack','叠片','Layers',stack),('tiles','四格','Tiles',tiles),('popup','弹窗','Popup',popup),('tabs','标签夹','Tabs',tabs),('tray','收纳盒','Tray',tray),('fan','展开的卡片','Fan',fan),('desk','干净桌面','Desktop',desk),('rack','文件架','Rack',rack)]
SIZES=[16,20,24,30,32,36,40,48,60,64,72,96,128,256]
def svg(f,small): s=S(small); f(s); return s.out()
def png(t,n): return subprocess.run(['rsvg-convert','-w',str(n),'-h',str(n)],input=t.encode(),capture_output=True,check=True).stdout
if __name__=='__main__':
    o=sys.argv[1]; os.makedirs(o,exist_ok=True)
    for id,_,_,f in ALL:
        big,sm=svg(f,False),svg(f,True); name='app' if id=='tabs' else 'logo-'+id; open(f'{o}/{name}.svg','w').write(big); P=[png(sm if n<=24 else big,n) for n in SIZES]
        k=6+16*len(P); h=struct.pack('<HHH',0,1,len(P))
        for n,p in zip(SIZES,P): h+=struct.pack('<BBBBHHII',n%256,n%256,0,0,1,32,len(p),k); k+=len(p)
        open(f'{o}/{name}.ico','wb').write(h+b''.join(P))
