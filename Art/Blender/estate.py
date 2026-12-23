# The Reborn estate for Water Road (Bruce 12-23): the iron-grown house and its broken clock tower, the hedge
# maze, the fence, the yews, the glasshouse, the graveyard, the orchard, the carriage house, the well.
# Headless with the bpy module:  python3 estate.py   writes Assets/WaterRoad/Art/Estate.fbx (WR_ART to change).
# Every estate-wide piece keeps the estate's own origin (estate_data.py): put at (870, ground, 198) it stands in place.
# Blender (x, -y, z) comes into Unity as (-x, z, y), which is just how the plan lies in the world.
import bpy, sys, math, random, os
HERE=os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0,HERE)
os.environ.setdefault('WR_ART',os.path.normpath(os.path.join(HERE,'..','..','Assets','WaterRoad','Art')))
import artkit
from estate_data import *
from mathutils import Vector, Matrix, Euler, noise
artkit.PALETTE.update({'Estate Stone':('#6E6468',.85,0),'Estate Trim':('#554C50',.8,0),'Estate Roof':('#3A343C',.8,0),'Estate Window':('#FF8A4A',.5,1.6),'Estate Dark':('#0C0B10',.3,0),
    'Estate Wood':('#4A3A30',.85,0),'Estate Hedge':('#39482C',.95,0),'Estate Yew':('#27331F',.95,0),'Estate Grave':('#8D8A84',.85,0),'Estate Pane':('#9FB8AE',.2,0),'Estate Soil':('#3B2F28',.95,0),'Estate Flower':('#8A3FB5',.6,.35),'Estate Stem':('#3C5A33',.9,0),'Estate Apple':('#B3201C',.35,0),'Weapon Steel':('#8E918D',.42,0),'Estate Clock':('#FFB070',.5,1.8)})
WALL,TRIM,ROOF,WIN,DARK,WOOD='Estate Stone','Estate Trim','Estate Roof','Estate Window','Estate Dark','Estate Wood'
IRON,EMB,PUR='Reborn Iron','Reborn Ember','Reborn Purple'
R=random.Random(11); pi=math.pi; X=lambda x,y,z:Vector((x,-y,z))
PIECES={}; CUR=None; WARPED=False
def piece(n,warped=False):
    global CUR,WARPED
    CUR=PIECES.setdefault(n,([],[],[],[])); WARPED=warped
def warp(p):            # old stone leans and settles a little, more the higher it is
    k=min(max(p.z,0)/20,1.6)*.2; n=noise.noise_vector(Vector((p.x*.045,p.y*.045,p.z*.03+3)))
    return Vector((p.x+n.x*2.2*k,p.y+n.y*2.2*k,p.z+n.z*1.5*k))
def mesh(m,V,F,smooth=False):
    A,B,M,S=CUR; k=len(A); A+=[warp(Vector(v)) if WARPED else Vector(v) for v in V]
    for f in F: B.append(tuple(i+k for i in f)); M.append(m); S.append(smooth)
def hexa(P,m): mesh(m,P,[(3,2,1,0),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)])
def box(x,y,a,b,z0,z1,m,M=None):
    P=[X(x,b,z0),X(a,b,z0),X(a,y,z0),X(x,y,z0),X(x,b,z1),X(a,b,z1),X(a,y,z1),X(x,y,z1)]; hexa([M@p for p in P] if M else P,m)
def walls(x,y,a,b,z0,z1,m,st=4):
    for i in range(st):
        z,Z=z0+(z1-z0)*i/st,z0+(z1-z0)*(i+1)/st
        for (p,q),(r,s) in(((x,y),(x,b)),((x,b),(a,b)),((a,b),(a,y)),((a,y),(x,y))):
            n=max(1,round(math.dist((p,q),(r,s))/4)); f=lambda t:(p+(r-p)*t,q+(s-q)*t)
            for j in range(n): c,d=f(j/n),f((j+1)/n); mesh(m,[X(*c,z),X(*d,z),X(*d,Z),X(*c,Z)],[(0,1,2,3)])
def gable(x,y,a,b,z,h,m,axis=None,over=.8,wall=None,holes=()):
    axis=axis or('x' if a-x>b-y else 'y'); wall=wall or WALL; lo,hi=(x,a) if axis=='x' else (y,b); c0,c1=(y,b) if axis=='x' else (x,a); mid=(c0+c1)/2; hw=(c1-c0)/2; sl=h/hw
    P=lambda u,v,zz:X(u,v,zz) if axis=='x' else X(v,u,zz); n=max(2,round((hi-lo)/2.6)); lo2,hi2=lo-over,hi+over
    for s in(-1,1):
        rows=[(mid,z+h),(mid+s*hw*.5,z+h*.5-.25),(mid+s*hw,z),(mid+s*(hw+over),z-over*sl*.45)]
        for i in range(n):
            u,w=lo2+(hi2-lo2)*i/n,lo2+(hi2-lo2)*(i+1)/n
            for k in range(3):
                if (s,i,k) in holes: continue
                q=[P(u,*rows[k]),P(w,*rows[k]),P(w,*rows[k+1]),P(u,*rows[k+1])]; mesh(m,q+[p-Vector((0,0,.28)) for p in q],[(0,1,2,3),(7,6,5,4),(2,3,7,6),(0,3,7,4),(1,2,6,5),(0,1,5,4)])
    for e in(lo,hi): mesh(wall,[P(e,c0,z),P(e,c1,z),P(e,mid+hw*.5,z+h*.5-.2),P(e,mid,z+h-.2),P(e,mid-hw*.5,z+h*.5-.2)],[(0,1,2,3,4)])
def oriented(o,n): n=Vector((n[0],-n[1],0)).normalized(); s=Vector((0,0,1)).cross(n); return lambda x,y,z:o+s*x+Vector((0,0,y))+n*z
def plate(fr,pts,z0,z1,m): n=len(pts); mesh(m,[fr(x,y,z0) for x,y in pts]+[fr(x,y,z1) for x,y in pts],[tuple(range(n,2*n))]+[(i,(i+1)%n,(i+1)%n+n,i+n) for i in range(n)])
def arch(w,h,p=4):
    s=h-w*.95; L=[(-w/2,0),(w/2,0)]; L+=[(w/2-w*(1-math.cos(t*pi/3/p)),s+w*math.sin(t*pi/3/p)) for t in range(p+1)]; L+=[(-x,y) for x,y in L[2:][::-1][1:]]; return L
def window(x,y,z,n,w=1.15,h=2.5,st=None):
    fr=oriented(X(x,y,z),n); st=st or R.choices(['lit','dark','board','broke'],(14,44,6,36))[0]
    plate(fr,arch(w+.42,h+.3),0,.14,TRIM); plate(fr,[(a,b+.06) for a,b in arch(w,h)],.1,.17,WIN if st=='lit' else DARK)
    if st in('lit','dark'):
        plate(fr,[(-.05,0),(.05,0),(.05,h*.97),(-.05,h*.97)],.17,.25,TRIM)
        for q in(.36,.7): plate(fr,[(-w/2,h*q),(w/2,h*q),(w/2,h*q+.09),(-w/2,h*q+.09)],.17,.25,TRIM)
    if st=='board':
        for k in range(4): a=R.uniform(-.18,.18); yy=h*(.12+.24*k); plate(fr,[(-w*.72,yy-a),(w*.72,yy+a),(w*.72,yy+a+.34),(-w*.72,yy-a+.34)],.18,.26,WOOD)
def lathe(c,prof,m,n=16,smooth=False,a0=0):
    V=[X(c[0]+max(r,.02)*math.cos(a0+2*pi*k/n),c[1]-max(r,.02)*math.sin(a0+2*pi*k/n),z) for r,z in prof for k in range(n)]
    mesh(m,V,[(i*n+k,i*n+(k+1)%n,(i+1)*n+(k+1)%n,(i+1)*n+k) for i in range(len(prof)-1) for k in range(n)],smooth)
def tube(P,w,m,n=6):
    V=[];F=[]; P=[Vector(p) for p in P]
    for i,p in enumerate(P):
        d=(P[min(i+1,len(P)-1)]-P[max(i-1,0)]).normalized(); u=d.cross(Vector((.31,.52,.79))).normalized(); v=d.cross(u); r=w[i] if isinstance(w,(list,tuple)) else w; V+=[p+(u*math.cos(2*pi*k/n)+v*math.sin(2*pi*k/n))*r for k in range(n)]
    for i in range(len(P)-1): F+=[(i*n+k,i*n+(k+1)%n,(i+1)*n+(k+1)%n,(i+1)*n+k) for k in range(n)]
    F+=[tuple(range(n))[::-1],tuple(range(len(V)-n,len(V)))]; mesh(m,V,F,n>5)
def chimney(x,y,z0,z1,w=1.7,d=1.3):
    walls(x-w/2,y-d/2,x+w/2,y+d/2,z0,z1,WALL,3); box(x-w/2-.25,y-d/2-.25,x+w/2+.25,y+d/2+.25,z1-1,z1-.6,TRIM); box(x-w/2-.18,y-d/2-.18,x+w/2+.18,y+d/2+.18,z1-.1,z1+.2,TRIM)
    for s in(-.4,.4): lathe((x+s,y),[(.26,z1+.2),(.2,z1+1.2),(.26,z1+1.3)],TRIM,6)
def dormer(x,y,z,n,w=2.2,h=2.3,d=3.4,rh=2.4,state=None):
    if n[1]: y2=y-n[1]*d; lo,hi=min(y,y2),max(y,y2); walls(x-w/2,lo,x+w/2,hi,z,z+h,WALL,1); gable(x-w/2,lo,x+w/2,hi,z+h,rh,ROOF,'y',.35)
    else: x2=x-n[0]*d; lo,hi=min(x,x2),max(x,x2); walls(lo,y-w/2,hi,y+w/2,z,z+h,WALL,1); gable(lo,y-w/2,hi,y+w/2,z+h,rh,ROOF,'x',.35)
    window(x,y,z+.25,n,.95,1.75,state)
# ================================================================ the house
bx=lambda b:(HX+b[0],HY+b[1],HX+b[2],HY+b[3]); wx0,wy0,wx1,wy1=bx(WEST); ex0,ey0,ex1,ey1=bx(EAST); kx0,ky0,kx1,ky1=bx(BACK); cx=(kx0+kx1)/2; tc=(HX+TOWER[0],HY+TOWER[1])
EH=(14.6,12.6,15); RH=(10.5,10,10); g0=EH[2]
holes=[{(1,i,k) for i in(8,9,10) for k in(0,1)}|{(1,11,1)},{(-1,i,k) for i in(9,10,11,12) for k in(0,1)}|{(-1,8,0)},{(1,i,k) for i in(10,11,12) for k in(0,1)}|{(1,9,1),(1,12,2)}]
fl=lambda e:[1.5,e/3+1.1,e*2/3+.95]
NAMES=('House_West','House_East','House_Back')
for i,(b,e,h) in enumerate(zip((WEST,EAST,BACK),EH,RH)):
    piece(NAMES[i],True); x,y,a,c=bx(b); walls(x,y,a,c,-.6,e,WALL,5); walls(x-.25,y-.25,a+.25,c+.25,-.6,1.1,TRIM,1); gable(x,y,a,c,e,h,ROOF,holes=holes[i])
    for z in(e/3+.25,e*2/3+.1): walls(x-.14,y-.14,a+.14,c+.14,z,z+.3,TRIM,1)
    walls(x-.3,y-.3,a+.3,c+.3,e-.45,e,TRIM,1); mesh(DARK,[X(x,y,e-.3),X(x,c,e-.3),X(a,c,e-.3),X(a,y,e-.3)],[(0,1,2,3)])
piece('House_West',True)
for z in fl(EH[0]):
    for y in(20,25.4,31,36.6): window(wx1,HY+y,z,(1,0))
    for y in(6,14,22,30,37): window(wx0,HY+y,z,(-1,0))
    for x in(4,10): window(HX+x,wy0,z,(0,-1))
for y in(20,28.5,37): dormer(wx1-.6,HY+y,EH[0]+.6,(1,0))
chimney(HX+7,HY+13,EH[0],29); box(wx0+3,HY+18,wx1-2,HY+31,EH[0]+.4,EH[0]+.5,EMB)
piece('House_East',True)
for z in fl(EH[1]):
    for y in(20.4,26,32): window(ex0,HY+y,z,(-1,0))
    for x in(53.6,57,60.4): window(HX+x,ey1,z,(0,1),st='lit' if z>8 and x==57 else None)
    for y in(4,12,20,28,34): window(ex1,HY+y,z,(1,0))
    for x in(54,60): window(HX+x,ey0,z,(0,-1))
window(HX+57,ey1,EH[1]+1.6,(0,1),1.5,3.2,'lit')
for y in(21,30): dormer(ex0+.6,HY+y,EH[1]+.6,(-1,0))
chimney(HX+61,HY+12,EH[1],26.5,1.8); chimney(HX+57.6,HY+30,EH[1],24.5,1.6); box(ex0+2,ey0+18,ex1-2,ey1-3,EH[1]+.4,EH[1]+.5,EMB)
piece('House_Back',True)
for z in fl(g0):
    for x in(17.4,22,26.6,38,42.4,46.8): window(HX+x,ky1,z,(0,1))
    for x in(17,22,27,32,37,42,47): window(HX+x,ky0,z,(0,-1))
walls(cx-5,ky1-1.5,cx+5,ky1+1.3,-.6,g0+1.6,WALL,5); gable(cx-5,ky1-9,cx+5,ky1+1.3,g0+1.6,8.6,ROOF,'y',.8)
for z in fl(g0)[1:]:
    for s in(-1.6,1.6): window(cx+s,ky1+1.3,z+.9,(0,1),1.35,3,'lit' if z>7 else None)
window(cx,ky1+1.3,g0+2.8,(0,1),1.5,3.3,'lit')
for x in(19,25.5,38.5,45): dormer(HX+x,ky1-.6,g0+.6,(0,1))
chimney(HX+20,HY+8,g0,28.5,2.2); chimney(HX+44,HY+8,g0,29.5,1.8); box(kx1-13,ky0+3,kx1-2,ky1-3,g0+.4,g0+.5,EMB)
# the porch and the front door: 3.2 m wide and 4.6 high, so the camera follows you to it
box(cx-4.9,ky1+1.3,cx+4.9,ky1+6.4,-.5,.24,TRIM)
for x in(-4.3,4.3): walls(cx+x-.6,ky1+4.9,cx+x+.6,ky1+6.2,.2,6.2,WALL,1); lathe((cx+x,ky1+5.55),[(.8,6.2),(.75,6.5),(.05,9.6)],TRIM,4,a0=pi/4)
gable(cx-4.5,ky1+1.3,cx+4.5,ky1+6,6.4,5,ROOF,'y',.3); lamp_=X(cx,ky1+4,5)
fr=oriented(X(cx,ky1+1.32,.24),(0,1)); plate(fr,arch(4.2,5.4),0,.2,TRIM); plate(fr,arch(3.4,4.8),.1,.26,WOOD); plate(fr,[(-.05,0),(.05,0),(.05,4.6),(-.05,4.6)],.24,.3,DARK)
for z in(.7,2.0,3.2): plate(fr,[(-1.62,z),(1.62,z),(1.62,z+.16),(-1.62,z+.16)],.25,.33,IRON)
for s in(-1,1): plate(fr,[(s*.3-.09,1.5),(s*.3+.09,1.5),(s*.3+.09,1.75),(s*.3-.09,1.75)],.3,.42,EMB)
# ---------- the broken clock tower, tall enough to show over the woods from the Waking Stone
r=6.2; tz=36; n=20; piece('House_Tower',True)
lathe(tc,[(r+.7,-.6),(r+.6,1.2),(r+.1,1.5)],TRIM,n); lathe(tc,[(r,1.4),(r,tz*.25),(r,tz*.5),(r-.1,tz*.75),(r,tz)],WALL,n)
for q in(.24,.45,.66,.84): lathe(tc,[(r,tz*q),(r+.3,tz*q+.1),(r+.3,tz*q+.4),(r,tz*q+.5)],TRIM,n)
ap=r*math.cos(pi/n)
for q,s in((.05,None),(.28,'lit'),(.5,'dark'),(.7,None)):
    for a in(0,pi/4,pi/2,-pi/4,-pi/2,pi): window(tc[0]+math.sin(a)*(ap-.03),tc[1]+math.cos(a)*(ap-.03),tz*q,(math.sin(a),math.cos(a)),1.2,3.1,st=s if a in(0,pi/2) else None)
def clock(a,z,rr=2.3):
    fr=oriented(X(tc[0]+math.sin(a)*ap,tc[1]+math.cos(a)*ap,z),(math.sin(a),math.cos(a))); C=lambda q:[(q*math.cos(t*pi/12),q*math.sin(t*pi/12)) for t in range(24)]
    plate(fr,C(rr+.4),-.3,.25,IRON); plate(fr,C(rr),.2,.3,'Estate Clock')
    for k in range(12): c,s=math.cos(k*pi/6),math.sin(k*pi/6); plate(fr,[(rr*.78*c+.07*s,rr*.78*s-.07*c),(rr*.95*c+.07*s,rr*.95*s-.07*c),(rr*.95*c-.07*s,rr*.95*s+.07*c),(rr*.78*c-.07*s,rr*.78*s+.07*c)],.3,.34,DARK)
    for t,l,w in((2.0,.55,.12),(1.25,.82,.09)): c,s=math.cos(t),math.sin(t); plate(fr,[(w*s,-w*c),(rr*l*c,rr*l*s),(-w*s,w*c)],.32,.4,DARK)
for a in(.62,-.95,2.6): clock(a,tz*.915)      # one toward the maze, one down the river toward the Waking Stone, one behind
for k in range(20):
    a=k*pi/10; h=tz+1.6+3.6*noise.noise(Vector((math.cos(a)*1.4,math.sin(a)*1.4,5))); lathe((tc[0]+(r-.35)*math.cos(a),tc[1]+(r-.35)*math.sin(a)),[(1.05,tz-.6),(.95,h),(.02,h+.05)],WALL,5)
lathe(tc,[(r-1,tz-.3),(.05,tz+.1)],EMB,20)
piece('House_Crown')
for k in range(9):
    a=k*2*pi/9+.2; P=[]
    for i in range(15): t=i/14; rr=r*(1.16+.5*math.sin(t*2.4))*(1-t**3*.93); P.append(X(tc[0]+rr*math.cos(a+t*.9),tc[1]+rr*math.sin(a+t*.9),tz*.5+(tz*.5+17)*t))
    tube(P,[.66*(1-i/14)**.6+.06 for i in range(15)],IRON,7); tube([p+(p-X(tc[0],tc[1],p.z)).normalized()*-.45 for p in P[4:12]],.12,EMB,4)
for a,z,l in((.1,tz*.6,10),(-.75,tz*.62,9),(.95,tz*.55,8)):
    fr=oriented(X(tc[0]+math.sin(a)*(r+1.6),tc[1]+math.cos(a)*(r+1.6),z),(math.sin(a),math.cos(a))); C=[(-1.1,0),(-1.1,-l),(-.5,-l-1.5),(0,-l),(.4,-l-1.2),(1.1,-l),(1.1,0)]; plate(fr,C,0,.07,PUR); plate(fr,[(-1.3,0),(1.3,0),(1.3,.2),(-1.3,.2)],-.1,.2,IRON)
# ---------- the iron: ribs gripping the wings, roots creeping over the walls
piece('House_Iron')
def rib(x,y,nx,ny,h,lean):
    P=[X(x+nx*(2.6*(1-t)**2+.35),y+ny*(2.6*(1-t)**2+.35),-.4+(h+.4)*t) for t in[i/8 for i in range(9)]]+[X(x-nx*t*lean,y-ny*t*lean,h+t*lean*1.5+.5) for t in(.25,.55,.85,1)]; P.append(P[-1]+Vector((0,0,3.4)))
    tube(P,[.55]*9+[.45,.38,.3,.22,.03],IRON); tube([p+Vector((nx,-ny,0))*.44 for p in P[1:8]],.08,EMB,4)
for x in(15.4,24.4,40.2,48.6): rib(HX+x,ky1,0,1,EH[2],5.5)
for y in(22.7,28.4,40.4): rib(wx1,HY+y,1,0,EH[0],5.5)
for y in(23.2,35.6): rib(ex0,HY+y,-1,0,EH[1],5.5)
for x in(51,63): rib(HX+x,ey1,0,1,EH[1],3)
for y in(8,26): rib(ex1,HY+y,1,0,EH[1],5.5)
for y in(10,28): rib(wx0,HY+y,-1,0,EH[0],5.5)
piece('House_Roots')
def creep(o,nn,seed,size,depth=3):
    q=random.Random(seed); fr=oriented(o,nn)
    def go(x,y,ang,L,w,k):
        P=[(x,y)]
        for i in range(6): ang+=q.uniform(-.34,.34); x+=math.cos(ang)*L/6; y=max(y+math.sin(ang)*L/6,.1); P.append((x,y))
        wd=[max(w*(1-.1*i),.03) for i in range(7)]; tube([fr(u,v,.1+wd[i]*.35) for i,(u,v) in enumerate(P)],wd,IRON,5)
        if k==depth: tube([fr(u,v,.12+wd[i+1]*1.33) for i,(u,v) in enumerate(P[1:5])],w*.1,EMB,4)
        if k:
            for j,sg in((3,1),(5,-1),(6,1)): go(*P[j],ang+sg*q.uniform(.45,.95),L*q.uniform(.5,.72),w*.58,k-1)
    go(0,0,size[1],size[0],size[2],depth)
for o,nn,sd,sz in((X(HX+51.2,ey1,3.5),(0,1),4,(5.2,.75,.42)),(X(HX+63,ey1,7.5),(0,1),9,(3.8,2.5,.34)),(X(HX+48.4,ky1,2),(0,1),5,(5.4,2.4,.42)),(X(HX+15.6,ky1,5),(0,1),12,(5,.6,.4)),(X(HX+40.2,ky1,7.4),(0,1),21,(3.6,1.2,.3)),(X(wx1,HY+40,4),(1,0),7,(5.6,1.0,.42)),(X(wx1,HY+28.4,6),(1,0),15,(4.6,.9,.36))): creep(o,nn,sd,sz)
for k,(a,z,tw) in enumerate(((-.35,.2,.9),(.25,1.2,-.8),(.95,.2,.7),(-1.2,.2,.8),(.6,5,.8))):
    q=random.Random(k+3)
    def round_(a,z,da,L,w,d):
        P=[]
        for i in range(9): P.append(X(tc[0]+math.sin(a)*(r+.15),tc[1]+math.cos(a)*(r+.15),z)); a+=da*.07+q.uniform(-.05,.05); z+=L/9
        wd=[max(w*(1-.08*i),.03) for i in range(9)]; tube(P,wd,IRON,5)
        if d>1: tube([p+(p-X(tc[0],tc[1],p.z)).normalized()*wd[i]*.98 for i,p in enumerate(P)][1:7],w*.09,EMB,4)
        if d:
            for j in(4,7): p=P[j]; round_(math.atan2(p.x-tc[0],-p.y-tc[1]),p.z,-da*q.uniform(.7,1.5),L*.6,w*.58,d-1)
    round_(a,z,tw,8.5,.42,2)
# ---------- the court: the dead tree and the barred well (barred: the way out after Ezra comes with the rooms)
def tree(M,H,seed,bend=0,mat='Bark',depth=4):
    q=random.Random(seed)
    def br(p,d,L,w,k):
        P=[p]; dd=d
        for i in range(4): dd=(dd+Vector((q.uniform(-.28,.28)+bend*.05,q.uniform(-.28,.28),q.uniform(-.1,.16)))).normalized(); P.append(P[-1]+dd*L/4)
        tube([M@p for p in P],[max(w*(1-.12*i),.012) for i in range(5)],mat,6 if k>2 else 4)
        if k:
            for i in range(3 if k>1 else 2): br(P[-1] if i<2 else P[2],(dd+Vector((q.uniform(-1,1),q.uniform(-1,1),q.uniform(-.25,.5)))).normalized(),L*q.uniform(.58,.8),w*.52,k-1)
    br(Vector((0,0,-.3)),Vector((bend*.2,0,1)).normalized(),H*.34,H*.034,depth)
piece('Court'); tree(Matrix.Translation(X(*COURT_TREE,0)),13,3,.6,depth=5)
lathe(WELL,[(1.9,-.3),(1.9,1.05),(1.5,1.05),(1.5,-.3)],WALL,14); lathe(WELL,[(1.5,.3),(.02,.3)],DARK,14)
for k in range(-3,4): w=math.sqrt(1.6**2-(k*.42)**2); tube([X(WELL[0]+k*.42,WELL[1]-w,1.08),X(WELL[0]+k*.42,WELL[1]+w,1.08)],.05,IRON,5)
for s in(-1,1): tube([X(WELL[0]+s*1.7,WELL[1],.9),X(WELL[0]+s*1.7,WELL[1],3.4)],.11,WOOD,6)
tube([X(WELL[0]-1.8,WELL[1],3.1),X(WELL[0]+1.8,WELL[1],3.1)],.1,WOOD,6); gable(WELL[0]-1.9,WELL[1]-1.3,WELL[0]+1.9,WELL[1]+1.3,3.3,1.2,ROOF,'x',.3,wall=WOOD)
# ================================================================ the maze
HH=3.7
def hedge(x0,y0,x1,y1,m='Estate Hedge',w=1.2,h=HH):   # a clipped hedge that nobody has clipped for a while
    L=math.dist((x0,y0),(x1,y1)); d=Vector((x1-x0,y1-y0))/L; s=Vector((-d.y,d.x)); a=-w/2; nl=max(2,round((L+w)/1.0)); prof=[(-1,-.1),(-1.04,.34),(-1.0,.68),(-.86,.97),(0,1.02),(.86,.97),(1.0,.68),(1.04,.34),(1,-.1)]; V=[]
    for i in range(nl+1):
        u=a+(L+w)*i/nl; end=.8 if i in(0,nl) else 1
        for j,(o,z) in enumerate(prof):
            c=Vector((x0,y0))+d*u+s*(o*w/2*(end if True else 1)); q=noise.noise_vector(Vector((c.x*.9,c.y*.9,z*3.1)))*.17; zz=h*z if z>0 else -.4; zz-=.12 if end<1 and z>.6 else 0
            V.append(X(c.x+q.x,c.y+q.y,zz+(q.z*1.1 if z>.5 else 0)))
    k=len(prof); F=[(i*k+j,i*k+j+1,(i+1)*k+j+1,(i+1)*k+j) for i in range(nl) for j in range(k-1)]+[tuple(range(k))[::-1],tuple(range(nl*k,nl*k+k))]; mesh(m,V,F,True)
RUNS=runs()
for a in RUNS: piece('Maze_%d%d'%(min(int((a[0]+a[2]-2*MX)/2//(COLS*CELL/3)),2),min(int((a[1]+a[3]-2*MY)/2//(ROWS*CELL/2)),1))); hedge(*a)
piece('Sundial'); lathe(SUNDIAL,[(2.6,-.3),(2.6,.22),(2.3,.22),(2.3,.44),(0,.44)],'Estate Grave',16); lathe(SUNDIAL,[(.55,.44),(.35,.7),(.3,1.1),(.62,1.3),(.7,1.42),(0,1.42)],'Estate Grave',12)
plate(oriented(X(*SUNDIAL,1.42),(1,0)),[(-.5,0),(.45,0),(.45,.62)],-.03,.03,IRON); mesh(DARK,[X(SUNDIAL[0]+a,SUNDIAL[1]+b,1.432) for a,b in((-.04,-.45),(-.5,.32),(-.42,.4),(.04,-.4))],[(0,1,2,3)])    # a painted shadow: it never moves
# ================================================================ the fence: spears of the seamless iron on a stone kerb
def fence(a,b,h=3.6,post=True,spear=.5):
    L=math.dist(a,b); d=((b[0]-a[0])/L,(b[1]-a[1])/L); at=lambda u,z:X(a[0]+d[0]*u,a[1]+d[1]*u,z); n=max(1,round(L/6)); fr=oriented(at(0,0),(-d[1],d[0])); sg=1 if (fr(1,0,0)-at(0,0)).dot(at(1,0)-at(0,0))>0 else -1
    plate(fr,[(0,-.5),(sg*L,-.5),(sg*L,.35),(0,.35)][::sg],-.22,.22,TRIM); plate(fr,[(0,-.5),(sg*L,-.5),(sg*L,.35),(0,.35)][::-sg],.22,-.22,TRIM); mesh(TRIM,[fr(0,.35,-.22),fr(0,.35,.22),fr(sg*L,.35,.22),fr(sg*L,.35,-.22)],[(0,1,2,3)])
    for z in(.8,h-.7): tube([at(0,z),at(L,z)],.055,IRON,4)
    m=int(L/spear)
    for i in range(1,m):
        u=L*i/m; j=.12*noise.noise(Vector((a[0]+u,a[1],3))); tube([at(u,.3),at(u,h-.25+j),at(u,h+.35+j)],[.036,.036,.004],IRON,4)
    if post:
        for i in range(n+1):
            u=L*i/n; p=(a[0]+d[0]*u,a[1]+d[1]*u); lathe(p,[(.34,-.5),(.34,.6),(.2,.8),(.16,h+.2),(.3,h+.35),(.24,h+.6),(.02,h+1.5)],IRON,6)
            if i%2: tube([X(p[0],p[1],.5)+Vector((math.cos(t*.9)*.24,math.sin(t*.9)*.24,t*.34)) for t in range(9)],[.09-.008*t for t in range(9)],IRON,5)
F_=FENCE+[FENCE[0]]
for i,(a,b) in enumerate(zip(F_,F_[1:])):
    segs=[(a,b)]
    if a[1]==200 and b[1]==200:
        segs=[(a,b)] if not(b[0]<GATE[0]<a[0]) else [(a,(GATE[0]+6.4,200)),((GATE[0]-6.4,200),b)]
    for s in segs:
        L=math.dist(*s); k=max(1,round(L/66))
        for j in range(k): p=lambda t:(s[0][0]+(s[1][0]-s[0][0])*t,s[0][1]+(s[1][1]-s[0][1])*t); piece('Fence_%d'%(len([q for q in PIECES if q.startswith('Fence')]))); fence(p(j/k),p((j+1)/k))
piece('Fence_Inner')
for a,b in INNER: fence(a,b,3.6)
def centred(n): piece(n)      # pieces placed one by one stand on their own origin
centred('Walk_Gate')          # the yew walk's barred gate, 8 m wide between its posts; it sinks away once opened
fence((-4,0),(4,0),3.4,False,.4); tube([X(-3.9,.12,.9),X(3.9,.12,2.7)],.09,IRON,5); tube([X(-3.9,.12,2.7),X(3.9,.12,.9)],.09,IRON,5); lathe((0,.1),[(.0,1.55),(.34,1.6),(.34,2.0),(.0,2.05)],EMB,10)
centred('Walk_Post'); lathe((0,0),[(.5,-.4),(.5,.5),(.34,.7),(.3,4.2),(.5,4.4),(.36,4.9),(.02,5.8)],IRON,8)
centred('Yew'); q=[(.35,-.2),(1.1,.3),(1.45,1.3),(1.3,2.6),(.95,4.2),(.5,5.7),(.03,6.8)]
nn=11; V=[]
for z_,(r_,z) in enumerate(q):
    for k in range(nn): a=2*pi*k/nn; v=X(r_*math.cos(a),r_*math.sin(a),z); V.append(v+noise.noise_vector(v*.9)*.22*min(r_,1))
mesh('Estate Yew',V,[(i*nn+(k+1)%nn,i*nn+k,(i+1)*nn+k,(i+1)*nn+(k+1)%nn) for i in range(len(q)-1) for k in range(nn)],True)
# ================================================================ the yard
gx,gy=(GLASS[2]-GLASS[0])/2,(GLASS[3]-GLASS[1])/2
centred('Glasshouse')
for s in(-1,1): box(-gx,s*gy-.2,gx,s*gy+.2,-.4,.8,WALL)
for s in(-1,1):
    for t in(-1,1): box(s*gx-.2,min(t*gy,t*1.8),s*gx+.2,max(t*gy,t*1.8),-.4,.8,WALL)
def ribm(x):
    for s in(-1,1): tube([X(x,s*gy,.7),X(x,s*gy,3.4),X(x,s*gy*.55,5.2),X(x,0,6.0)],.08,IRON,5)
N_=9
for i in range(N_+1): ribm(-gx+2*gx*i/N_)
for s in(-1,1):
    for y,z in((gy,3.4),(gy,2.1),(gy*.55,5.2)): tube([X(-gx,s*y,z),X(gx,s*y,z)],.06,IRON,4)
tube([X(-gx,0,6),X(gx,0,6)],.1,IRON,5)
for s in(-1,1):
    for t in(-1.8,1.8): tube([X(s*gx,t,-.2),X(s*gx,t,3.4)],.09,IRON,5)
    tube([X(s*gx,-1.8,3.4),X(s*gx,1.8,3.4)],.09,IRON,5)
centred('Glasshouse_Panes'); q=random.Random(8)
for i in range(N_):
    a,b=-gx+2*gx*i/N_+.08,-gx+2*gx*(i+1)/N_-.08
    for s in(-1,1):
        for (y0,z0),(y1,z1) in(((gy,.8),(gy,2.1)),((gy,2.1),(gy,3.4)),((gy,3.4),(gy*.55,5.2)),((gy*.55,5.2),(0,6))):
            if q.random()<.3: continue
            if q.random()<.25: mesh('Estate Pane',[X(a,s*y0,z0),X(b,s*y0,z0),X(b+(a-b)*q.uniform(.3,.8),s*(y0+(y1-y0)*.7),z0+(z1-z0)*.7),X(a,s*(y0+(y1-y0)*.4),z0+(z1-z0)*.4)],[(0,1,2,3)])
            else: mesh('Estate Pane',[X(a,s*y0,z0),X(b,s*y0,z0),X(b,s*y1,z1),X(a,s*y1,z1)],[(0,1,2,3)])
centred('Glasshouse_Beds')
for s in(-1,1): box(-gx+1.4,s*3.1-1,gx-1.4,s*3.1+1,-.2,.55,TRIM); box(-gx+1.55,s*3.1-.85,gx-1.55,s*3.1+.85,.5,.62,'Estate Soil')
centred('Flower')             # faces +y here (Unity +z): the head turns to follow whoever is near
tube([X(0,0,0),X(.02,-.03,.4),X(0,.05,.82),X(0,.16,.95)],[.025,.022,.018,.016],'Estate Stem',5)
for a in(.6,2.4,4.2): mesh('Estate Stem',[X(0,0,.22+a*.05),X(.16*math.cos(a)+.05*math.sin(a),.16*math.sin(a)-.05*math.cos(a),.36+a*.05),X(.34*math.cos(a),.34*math.sin(a),.3+a*.05),X(.16*math.cos(a)-.05*math.sin(a),.16*math.sin(a)+.05*math.cos(a),.36+a*.05)],[(0,1,2,3),(3,2,1,0)])
for k in range(8):
    a=k*pi/4; c,s=math.cos(a),math.sin(a); f=lambda r_,o,d:X(c*r_-s*o,.18+d,.97+s*r_+c*o); mesh('Estate Flower',[f(.05,0,0),f(.15,-.06,.05),f(.27,0,.1),f(.15,.06,.05)],[(0,1,2,3),(3,2,1,0)])
lathe_=[X(.07*math.cos(k*pi/4),.2,.97+.07*math.sin(k*pi/4)) for k in range(8)]; mesh(DARK,lathe_,[tuple(range(8)),tuple(range(8))[::-1]]); mesh(EMB,[X(.03*math.cos(k*pi/3),.215,.97+.03*math.sin(k*pi/3)) for k in range(6)],[tuple(range(6)),tuple(range(6))[::-1]])
# tombstones: four shapes, 0.9 to 1.6 m, face +y
def stone(n,out,t=.2,base=True):
    centred(n); fr=oriented(X(0,0,0),(0,1)); m='Estate Grave'; plate(fr,out,-t/2,t/2,m); plate(oriented(X(0,0,0),(0,-1)),[(-x,y) for x,y in out][::-1],-t/2,t/2,m)
    if base: box(-.62,-.26,.62,.26,-.3,.14,m)
rnd=lambda w,h:[(-w/2,-.3),(w/2,-.3)]+[(w/2*math.cos(k*pi/8),h-w/2+w/2*math.sin(k*pi/8)) for k in range(9)]
stone('Grave_A',rnd(.9,1.35)); stone('Grave_B',[(-.42,-.3),(.42,-.3),(.42,1.0),(.2,1.2),(0,1.38),(-.2,1.2),(-.42,1.0)]); stone('Grave_C',arch(.95,1.5)); 
stone('Grave_Cross',[(-.11,-.3),(.11,-.3),(.11,.95),(.42,.95),(.42,1.17),(.11,1.17),(.11,1.6),(-.11,1.6),(-.11,1.17),(-.42,1.17),(-.42,.95),(-.11,.95)],.18)
stone('Grave_Big',rnd(1.5,2.1),.32)
centred('Open_Grave'); box(-.62,-1.2,.62,1.2,-.02,.04,DARK)    # the hole reads as black; its spoil lies beside it
for a in((-.8,-1.4,.8,-1.18),(-.8,1.18,.8,1.4),(-.86,-1.4,-.6,1.4),(.6,-1.4,.86,1.4)): box(*a,-.2,.12,'Estate Soil')
V=[];nn=9
for j,(r_,z) in enumerate(((1.0,-.1),(.8,.35),(.4,.62),(.02,.7))):
    for k in range(nn): a=2*pi*k/nn; v=X(1.9+r_*.75*math.cos(a),r_*1.5*math.sin(a),z); V.append(v+noise.noise_vector(v*1.7)*.12)
mesh('Estate Soil',V,[(i*nn+(k+1)%nn,i*nn+k,(i+1)*nn+k,(i+1)*nn+(k+1)%nn) for i in range(3) for k in range(nn)]); tube([X(1.7,.2,.3),X(1.5,-.3,1.7)],.03,WOOD,5)
centred('Orchard_Tree'); tree(Matrix.Identity(4),6.5,5,0,depth=3)     # one tree, used for every tree in the orchard
centred('Apple'); lathe((0,0),[(.0,-.09),(.07,-.07),(.1,0),(.08,.06),(.02,.07)],'Estate Apple',9,True); tube([X(0,0,.05),X(.01,0,.13)],.008,'Bark',4)
centred('Jetty')
for k in range(24): box(-1.15,.25+k*.5,1.15,.68+k*.5,.0,.09,WOOD,Matrix.Rotation(R.uniform(-.02,.02),4,'Z'))
for s in(-1,1):
    tube([X(s*.9,0,-.1),X(s*.9,12.2,-.1)],.1,WOOD,5)
    for y in(.6,4.4,8.2,11.8): tube([X(s*1.2,y,-3.2),X(s*1.2,y,.75 if y>8 else .35)],.12,WOOD,6)
centred('Carriage_House'); a,b=(CARRIAGE[2]-CARRIAGE[0])/2,(CARRIAGE[3]-CARRIAGE[1])/2
walls(-a,-b,a,b,-.5,5,WALL,2); walls(-a-.2,-b-.2,a+.2,b+.2,-.5,.8,TRIM,1); gable(-a,-b,a,b,5,5.5,ROOF,'y',.7)
for x in(-4,4): fr=oriented(X(x,b,0),(0,1)); plate(fr,arch(4.4,4.6),0,.16,TRIM); plate(fr,arch(3.8,4.2),.1,.22,WOOD if x<0 else DARK)
window(0,b,6.6,(0,1),1.2,2.2,'dark'); [window(-a,y,2,(-1,0),1.1,2) for y in(-4,0,4)]
centred('Fountain')           # the forecourt's dry fountain: a hooded figure with nothing under the hood
lathe((0,0),[(3.4,-.3),(3.4,.7),(3.0,.7),(3.0,.25),(.9,.25),(.8,.9),(.95,1.05),(0,1.05)],'Estate Grave',18)
V=[];nn=12
for r_,z,o in((.62,1.05,0),(.5,1.7,0),(.4,2.5,.02),(.46,2.95,.03),(.3,3.2,.05),(.29,3.45,.08),(.2,3.72,.03),(.02,3.82,-.03)):
    for k in range(nn): a=2*pi*k/nn; V.append(X(r_*math.cos(a)*(1+.09*(k%2)),r_*.8*math.sin(a)*(1+.09*(k%2))+o,z))
mesh('Estate Grave',V,[(i*nn+(k+1)%nn,i*nn+k,(i+1)*nn+k,(i+1)*nn+(k+1)%nn) for i in range(7) for k in range(nn)]); plate(oriented(X(0,.31,3.22),(0,1)),[(-.15,0),(.15,0),(.17,.24),(0,.42),(-.17,.24)],0,.06,DARK)
[tube([X(s*.42,.05,2.85),X(s*.6,.35,2.3),X(s*.38,.72,2.15)],[.17,.15,.1],'Estate Grave',6) for s in(-1,1)]
centred('Scythe')             # the undertaker's, standing on its butt
tube([X(0,0,0),X(.03,0,.8),X(-.02,0,1.5),X(.02,0,2.25)],[.024,.026,.024,.022],WOOD,6); tube([X(0,0,1.05),X(.02,.2,1.1)],.018,WOOD,5)
B_=[(.02,2.2),(.35,2.3),(.7,2.2),(1.0,1.92),(.68,2.1),(.35,2.17),(.02,2.08)]; mesh('Weapon Steel',[X(x,-.008,z) for x,z in B_]+[X(x,.008,z) for x,z in B_],[(6,5,1,0),(5,4,2,1),(4,3,2),(7,8,12,13),(8,9,11,12),(9,10,11)]+[(i,(i+1)%7,(i+1)%7+7,i+7) for i in range(7)])
# ================================================================ out
artkit.clear_scene(); obs=[]
for n,(A,B,M,S) in PIECES.items():
    me=bpy.data.meshes.new('Estate_'+n); me.from_pydata(A,[],B); names=list(dict.fromkeys(M)); [me.materials.append(artkit.material(m)) for m in names]; idx={m:i for i,m in enumerate(names)}
    me.polygons.foreach_set('material_index',[idx[m] for m in M]); me.polygons.foreach_set('use_smooth',S); me.validate(); o=bpy.data.objects.new('Estate_'+n,me); bpy.context.scene.collection.objects.link(o); obs.append(o)
if __name__=='__main__':
    print({o.name[7:]:artkit.tris([o]) for o in obs},'total',artkit.tris(obs)); f=artkit.export(obs,'Estate.fbx'); print(f,os.path.getsize(f)//1024,'KB')
