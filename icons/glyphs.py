import re,math,subprocess
from draw import I,star
f=lambda v:('%.1f'%v).rstrip('0').rstrip('.')
def C(x,y,r): return f"M{f(x-r)} {f(y)} A{f(r)} {f(r)} 0 1 1 {f(x+r)} {f(y)} A{f(r)} {f(r)} 0 1 1 {f(x-r)} {f(y)} Z"
def EL(x,y,a,b): return f"M{f(x-a)} {f(y)} A{f(a)} {f(b)} 0 1 1 {f(x+a)} {f(y)} A{f(a)} {f(b)} 0 1 1 {f(x-a)} {f(y)} Z"
def RR(x,y,w,h,r): return f"M{f(x+r)} {f(y)} H{f(x+w-r)} A{r} {r} 0 0 1 {f(x+w)} {f(y+r)} V{f(y+h-r)} A{r} {r} 0 0 1 {f(x+w-r)} {f(y+h)} H{f(x+r)} A{r} {r} 0 0 1 {f(x)} {f(y+h-r)} V{f(y+r)} A{r} {r} 0 0 1 {f(x+r)} {f(y)} Z"
def P(*p,close=True): return "M"+" L".join(f"{f(a)} {f(b)}" for a,b in p)+(" Z" if close else "")
def rot(pts,deg,cx,cy):
    a=math.radians(deg); return [(cx+(x-cx)*math.cos(a)-(y-cy)*math.sin(a),cy+(x-cx)*math.sin(a)+(y-cy)*math.cos(a)) for x,y in pts]
F=lambda d:('F',0,d); R=lambda w,d:('R',w,d); S=lambda w,d:('S',w,d)
def gear(cx,cy,ro,ri,n):
    p=[]
    for i in range(n):
        for k,r in ((-.29,ri),(-.17,ro),(.17,ro),(.29,ri)):
            a=2*math.pi*(i+k)/n-math.pi/2; p.append((cx+r*math.cos(a),cy+r*math.sin(a)))
    return P(*p)
def st(cx,cy,R0,r0,n=5): return P(*[(cx+(R0 if i%2==0 else r0)*math.sin(math.pi*i/n),cy-(R0 if i%2==0 else r0)*math.cos(math.pi*i/n)) for i in range(2*n)])
heart=lambda cx,cy,s:f"M{f(cx)} {f(cy+62*s)} C{f(cx-30*s)} {f(cy+38*s)} {f(cx-72*s)} {f(cy+8*s)} {f(cx-72*s)} {f(cy-24*s)} C{f(cx-72*s)} {f(cy-50*s)} {f(cx-52*s)} {f(cy-64*s)} {f(cx-34*s)} {f(cy-64*s)} C{f(cx-18*s)} {f(cy-64*s)} {f(cx-6*s)} {f(cy-54*s)} {f(cx)} {f(cy-42*s)} C{f(cx+6*s)} {f(cy-54*s)} {f(cx+18*s)} {f(cy-64*s)} {f(cx+34*s)} {f(cy-64*s)} C{f(cx+52*s)} {f(cy-64*s)} {f(cx+72*s)} {f(cy-50*s)} {f(cx+72*s)} {f(cy-24*s)} C{f(cx+72*s)} {f(cy+8*s)} {f(cx+30*s)} {f(cy+38*s)} {f(cx)} {f(cy+62*s)} Z"
cloud=lambda x,y,s:f"M{f(x+34*s)} {f(y+96*s)} C{f(x+12*s)} {f(y+96*s)} {f(x)} {f(y+82*s)} {f(x)} {f(y+64*s)} C{f(x)} {f(y+47*s)} {f(x+13*s)} {f(y+34*s)} {f(x+29*s)} {f(y+33*s)} C{f(x+35*s)} {f(y+13*s)} {f(x+53*s)} {f(y)} {f(x+75*s)} {f(y)} C{f(x+100*s)} {f(y)} {f(x+119*s)} {f(y+17*s)} {f(x+123*s)} {f(y+40*s)} C{f(x+139*s)} {f(y+42*s)} {f(x+150*s)} {f(y+53*s)} {f(x+150*s)} {f(y+68*s)} C{f(x+150*s)} {f(y+84*s)} {f(x+138*s)} {f(y+96*s)} {f(x+120*s)} {f(y+96*s)} Z"
PAL={'紫':('#8A63FF','#5227D6'),'橙粉':('#FF8748','#E22E70'),'蓝':('#3B95FF','#1150CC'),'绿':('#34C46B','#0B8344'),'灰':('#7E8CA6','#47536B'),
 '琥珀':('#E89A10','#B06A00'),'青':('#16A5B8','#0B6B80'),'玫红':('#E0559F','#A8246B'),'棕':('#A67C55','#6B4A30'),'红':('#F05A52','#B3261E')}
pen=lambda cx,cy,L,w,d:[P(*rot([(cx-w/2,cy-L/2),(cx+w/2,cy-L/2),(cx+w/2,cy+L/2-w*.9),(cx,cy+L/2),(cx-w/2,cy+L/2-w*.9)],d,cx,cy)),
                      P(*rot([(cx-w/2-12,cy-L/2+w*.62),(cx+w/2+12,cy-L/2+w*.62)],d,cx,cy),close=False)]
pn=pen(148,122,142,30,42)
sun=C(92,104,17)
# id: 名称, 关键词, 颜色, 后层, 前层, 挖空
G=[
('music','音乐','音乐,歌,music,spotify,网易云','玫红',[F(C(128,130,78))],[S(17,"M104 172 V84 L170 72 V158"),F(EL(88,174,25,20)),F(EL(154,160,25,20)),F("M96 78 L178 63 V94 L96 109 Z")],[]),
('video','影音','视频,影音,电影,动漫,番,影视,video,movie,film','红',[F(RR(40,66,176,128,30))],[R(18,P((110,102),(158,130),(110,158)))],[]),
('photo','图片','图片,照片,相册,壁纸,photo,image','青',[F(RR(42,62,172,136,28))],[R(14,P((62,184),(108,126),(136,158),(160,132),(194,184))),F(sun)],[]),
('write','写作','写作,文章,笔记,write,note','橙粉',[F(RR(48,54,128,152,26))],[R(8,pn[0])],[S(8,pn[1])]),
('novel','小说','小说,书架,阅读,novel,book','棕',[F(RR(66,64,136,148,20))],[F(RR(52,46,136,144,20))],[F("M130 46 H162 V104 L146 90 L130 104 Z")]),
('study','学习','学习,课程,考试,教程,study,learn','蓝',[F("M124 88 C104 70 72 66 48 70 C43 71 40 75 40 80 V172 C40 178 45 182 51 181 C76 177 104 182 124 198 Z")],[F("M132 88 C152 70 184 66 208 70 C213 71 216 75 216 80 V172 C216 178 211 182 205 181 C180 177 152 182 132 198 Z")],[]),
('doc','文档','文档,文件,资料,doc,office','蓝',[F(RR(84,46,116,144,24))],[F(RR(54,70,116,142,24))],[S(12,"M82 112 H142"),S(12,"M82 140 H142"),S(12,"M82 168 H118")]),
('code','编程','代码,编程,开发,code,dev','灰',[F(RR(38,60,180,140,30))],[S(18,"M98 102 L70 130 L98 158"),S(18,"M158 102 L186 130 L158 158"),S(16,"M140 92 L116 168")],[]),
('puzzle','Mod','mod,插件,拼图,plugin','紫',[F(C(166,96,46))],[F("M58 98 H92 C86 74 96 60 112 60 C128 60 138 74 132 98 H166 A10 10 0 0 1 176 108 V130 C200 124 214 134 214 150 C214 166 200 176 176 170 V198 A10 10 0 0 1 166 208 H58 A10 10 0 0 1 48 198 V108 A10 10 0 0 1 58 98 Z")],[]),
('download','下载','下载,迅雷,download','绿',[F("M44 138 A12 12 0 0 1 56 126 H200 A12 12 0 0 1 212 138 V178 A28 28 0 0 1 184 206 H72 A28 28 0 0 1 44 178 Z")],[S(22,"M128 56 V146"),S(22,"M92 114 L128 150 L164 114")],[]),
('cloud','网盘','网盘,云,cloud,drive,onedrive,同步','青',[F(cloud(88,54,.8))],[F(cloud(38,96,1.02))],[]),
('web','浏览器','浏览器,网页,网站,web,browser','蓝',[F(C(150,108,60))],[F(C(112,142,70))],[S(9,EL(112,142,30,66)),S(9,"M46 142 H178")]),
('mail','邮件','邮件,邮箱,mail,email','青',[F(RR(40,68,176,128,28))],[R(12,"M58 74 H198 L142 126 C133 134 123 134 114 126 Z")],[]),
('people','联系人','联系人,朋友,家人,people,team','绿',[F(C(168,92,30)),F("M118 196 C118 156 138 136 168 136 C198 136 218 156 218 196 Z")],[F(C(100,100,36)),F("M38 208 C38 166 62 146 100 146 C138 146 162 166 162 208 Z")],[]),
('calendar','日程','日程,日历,计划,待办,calendar,todo','红',[F(RR(46,60,164,148,30))],[F("M76 60 H180 A30 30 0 0 1 210 90 V112 H46 V90 A30 30 0 0 1 76 60 Z"),F(C(90,142,11)),F(C(128,142,11)),F(C(166,142,11)),F(C(90,176,11)),F(C(128,176,11))],[]),
('clock','时间','时间,时钟,番茄,clock,time','琥珀',[F(C(156,104,58))],[F(C(116,140,72))],[S(13,"M116 98 V142 L146 158")]),
('money','财务','财务,记账,银行,理财,投资,钱,money,bank,finance','琥珀',[F(C(156,102,56))],[F(C(114,142,70))],[S(13,"M138 118 C132 108 124 104 114 104 C100 104 90 111 90 123 C90 149 138 135 138 161 C138 173 128 180 114 180 C103 180 94 175 89 165"),S(13,"M114 92 V192")]),
('chart','数据','数据,图表,分析,股票,data,chart','绿',[F(RR(46,128,46,76,14)),F(RR(164,96,46,108,14))],[F(RR(105,54,46,150,14))],[]),
('shop','购物','购物,淘宝,京东,shop,amazon,buy','橙粉',[S(16,"M92 96 V82 A36 36 0 0 1 164 82 V96")],[F("M70 90 H186 A14 14 0 0 1 200 103 L208 182 A24 24 0 0 1 184 208 H72 A24 24 0 0 1 48 182 L56 103 A14 14 0 0 1 70 90 Z")],[S(13,"M98 126 A30 30 0 0 0 158 126")]),
('power','电气','电气,电力,电,electrical,power','琥珀',[F(C(128,130,80))],[R(12,P((144,58),(84,142),(122,142),(110,204),(174,114),(134,114)))],[]),
('drawing','图纸','图纸,制图,cad,revit,工程,drawing,blueprint','青',[F(RR(40,58,176,144,24))],[R(14,P((72,86),(72,180),(178,180)))],[R(6,P((96,132),(96,158),(126,158)))]),
('tools','工具','工具,tool,utility','灰',[S(26,"M82 178 L136 124"),S(14,"M136 124 L182 78"),R(8,P((176,64),(196,84),(206,54)))],[S(28,"M118 120 L176 178"),F("M118 72 C102 50 70 46 50 60 L80 88 L74 104 L58 110 L36 82 C24 108 40 144 76 148 C98 150 120 138 126 114 C130 98 126 82 118 72 Z")],[]),
('gear','系统','系统,设置,system,setting','灰',[R(8,gear(168,96,46,34,8))],[R(8,gear(108,142,72,54,8))],[F(C(108,142,25))]),
('server','服务器','服务器,虚拟机,server,nas,vm','蓝',[F(RR(44,60,168,64,20))],[F(RR(44,136,168,64,20))],[F(C(78,168,10)),S(12,"M146 168 H184")]),
('phone','手机','手机,安卓,phone,android','紫',[F(RR(104,44,104,156,24))],[F(RR(54,76,92,136,22))],[S(11,"M86 190 H114")]),
('shield','安全','安全,密码,杀毒,vpn,security','绿',[F("M128 44 C152 62 178 70 206 72 V124 C206 168 172 198 128 214 Z")],[F("M128 44 C104 62 78 70 50 72 V124 C50 168 84 198 128 214 Z")],[]),
('archive','归档','归档,压缩,备份,archive,backup,zip','棕',[F(RR(40,58,176,50,16))],[F("M52 118 H204 V180 A26 26 0 0 1 178 206 H78 A26 26 0 0 1 52 180 Z")],[S(14,"M106 146 H150")]),
('design','设计','设计,绘画,画画,美术,design,art,ps','玫红',[S(20,"M150 132 L206 60")],[F("M116 66 C68 66 38 96 38 138 C38 180 70 208 110 208 C128 208 134 198 130 186 C126 172 134 162 150 162 H172 C190 162 198 150 196 134 C190 92 160 66 116 66 Z")],[F(C(80,132,13)),F(C(106,102,13)),F(C(82,168,11))]),
('heart','收藏','收藏,喜欢,最爱,favorite,love','红',[F(heart(158,112,.78))],[F(heart(110,140,.98))],[]),
('star','常用','常用,重要,star,important','琥珀',[R(12,st(166,96,48,23))],[R(16,st(108,144,70,34))],[]),
('home','生活','生活,家,home,life','橙粉',[F("M62 120 H194 V182 A24 24 0 0 1 170 206 H86 A24 24 0 0 1 62 182 Z")],[R(18,P((128,56),(206,122),(50,122)))],[F("M110 206 V172 A18 18 0 0 1 146 172 V206 Z")]),
('travel','旅行','旅行,地图,出行,travel,map','红',[F(EL(128,186,76,24))],[F("M128 194 C98 162 72 136 72 102 A56 56 0 0 1 184 102 C184 136 158 162 128 194 Z")],[F(C(128,102,22))]),
('coffee','休闲','休闲,咖啡,美食,coffee,food,relax','棕',[S(16,"M174 118 H186 A24 24 0 0 1 186 166 H172"),S(13,"M92 82 C84 70 100 62 92 48"),S(13,"M134 82 C126 70 142 62 134 48")],[F("M48 100 H178 V152 A48 48 0 0 1 130 200 H96 A48 48 0 0 1 48 152 Z")],[]),
('health','健康','健康,运动,健身,health,sport,fitness','绿',[F(heart(128,136,1.12))],[F("M112 82 H144 V114 H176 V146 H144 V178 H112 V146 H80 V114 H112 Z")],[]),
('cat','猫','猫,宠物,cat,pet','橙粉',[F(C(128,130,82))],[R(10,"M72 72 L104 94 C120 90 136 90 152 94 L184 72 V136 C184 170 160 190 128 190 C96 190 72 170 72 136 Z")],[F(C(104,136,10)),F(C(152,136,10)),S(8,"M118 160 C122 166 126 166 128 160 C130 166 134 166 138 160")]),
('paw','宠物','萌宠,paw,动物','棕',[F(EL(64,118,19,25)),F(EL(104,78,20,27)),F(EL(152,78,20,27)),F(EL(192,118,19,25))],[F("M128 116 C158 116 188 150 188 178 C188 198 174 208 156 204 C138 199 118 199 100 204 C82 208 68 198 68 178 C68 150 98 116 128 116 Z")],[]),
]
# 原来五个也转成同一格式，方便换颜色
def conv(svg):
    out=[]
    for m in re.finditer(r'<(\w+) ([^>]*)/>',svg):
        t,a=m[1],dict(re.findall(r'([\w-]+)="([^"]*)"',m[2])); w=float(a.get('stroke-width',0))
        if t=='circle': d=C(float(a['cx']),float(a['cy']),float(a['r'])); 
        elif t=='rect': d=RR(*[float(a[k]) for k in('x','y','width','height')],int(a['rx']))
        else: d=norm(a['d'])
        out.append(S(w,d) if a.get('fill')=='none' or 'fill="none"' in m[0] else R(w,d) if w else F(d))
    return out
def norm(d):
    o=[]
    for c,a in re.findall(r'([A-Za-z])([^A-Za-z]*)',d):
        n=re.findall(r'-?\d*\.?\d+',a) if c not in 'aA' else re.findall(r'-?\d*\.?\d+',a)
        o.append(c+' '.join(n))
    return ' '.join(o)
base=[(k,t,kw,c,conv(I[k]['back']),conv(I[k]['front']),conv(I[k].get('cut','')+I[k].get('cut2',''))) for k,t,kw,c in (
 ('game','游戏','游戏,game','紫'),('ai','AI','ai,人工智能','橙粉'),('work','工作','工作,公司,work','蓝'),('social','社交','社交,聊天,social,chat','绿'),('other','其他','其他,杂物,other','灰'))]
# game 的 cut 需要强制描边
base[0]=base[0][:6]+([S(14,"M90 99 V133"),S(14,"M73 116 H107"),F(C(186,117,12))],)
G=base+G
def el(l,p): 
    return ''.join(f'<path d="{d}" fill="{"none" if t=="S" else p}" stroke="{p if t!="F" else "none"}" stroke-width="{w}" stroke-linecap="round" stroke-linejoin="round"/>' for t,w,d in l)
if __name__=='__main__':
    from variants import wrap,lg,FBs,FFs,FB,FF
    enc=lambda l:'~'.join(f'{t}{f(w)}:{d}' for t,w,d in l)
    open('../app/glyphs.txt','w',encoding='utf-8').write('\n'.join('|'.join([k,t,kw,c,enc(b),enc(fr),enc(cu)]) for k,t,kw,c,b,fr,cu in G))
    def icon(g,small):
        k,t,kw,c,b,fr,cu=g; a,z=PAL[c]; sc,ty=(.8,22) if small else (.66,26)
        gl=f'<g transform="translate(128,{128+ty}) scale({sc}) translate(-128,-128)"><g opacity="{.7 if small else .6}">{el(b,"#fff")}</g>{el(fr,"#fff")}{el(cu,z)}</g>'
        body=f'<path d="{FBs}" fill="{z}"/><path d="{FFs}" fill="url(#c)"/>' if small else f'<path d="{FB}" fill="{z}"/><rect x="58" y="66" width="140" height="80" rx="14" fill="#fff" opacity=".85"/><path d="{FF}" fill="url(#c)"/>'
        return wrap(lg('c',a,z,74,228),body+gl)
    from PIL import Image,ImageDraw,ImageFont
    import io
    def png(s,z): return Image.open(io.BytesIO(subprocess.run(['rsvg-convert','-w',str(z),'-h',str(z)],input=s.encode(),capture_output=True,check=True).stdout)).convert('RGBA')
    FT=lambda s:ImageFont.truetype('/usr/share/fonts/opentype/noto/NotoSansCJK-Regular.ttc',s,index=2)
    n=len(G); cols=7; rows=(n+cols-1)//cols; W=Image.new('RGB',(cols*170+40,rows*158+30),(255,255,255)); d=ImageDraw.Draw(W)
    for i,g in enumerate(G):
        x=20+i%cols*170; y=20+i//cols*158; a=png(icon(g,False),104); W.paste(a,(x+10,y),a); b=png(icon(g,True),24); W.paste(b,(x+124,y+42),b); d.text((x+62,y+118),g[1],font=FT(17),fill=(60,66,80),anchor='mm')
    W.save('/mnt/user-data/outputs/图标库.png'); print(n)
