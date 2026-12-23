# The rooms inside the Reborn house for Water Road (Bruce 12-23): three floors and what is under them, on the
# floor plan he approved, furnished.  python3 house.py  writes Assets/WaterRoad/Art/House.fbx (WR_ART to change)
# and Scripts/Runtime/World/HouseLayout.Data.cs: rooms, doors, what blocks you, lights, places, pictures.
# The plan's metres are stretched by S inside, so a fight has room; people and furniture keep their real size.
# Axes as in estate.py: plan (x, y down the page) is Blender (x, -y) and comes into Unity as (-x, y).
import bpy, bmesh, sys, math, random, os
HERE=os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0,HERE)
os.environ.setdefault('WR_ART',os.path.normpath(os.path.join(HERE,'..','..','Assets','WaterRoad','Art')))
import artkit
from mathutils import Vector as V, Matrix, Euler
S=1.25; pi=math.pi; R=random.Random(23)
artkit.PALETTE.update({'House Panel':('#4A3226',.6,0),'House Wood':('#5E4230',.6,0),'House Boards':('#5B4333',.6,0),'House Paper':('#5C3A5A',.9,0),'House Plaster':('#7D766C',.9,0),'House Nursery':('#6C8286',.9,0),
    'House Paint':('#A9A294',.7,0),'House Ceiling':('#4E4844',.9,0),'House Flags':('#6B6660',.8,0),'House Stone':('#67626A',.85,0),'House Cloth':('#53305E',.9,0),'House Linen':('#C9BDA4',.9,0),'House Gold':('#B58A3C',.35,0),
    'House Black':('#15131A',.4,0),'House Moon':('#8FA0E8',.5,.9),'House Flame':('#FFA850',.5,4),'House Wax':('#E0D2B0',.6,0),'House China':('#D8D2C6',.3,0),'House Meat':('#8A4A24',.5,0),'House Red':('#8E2420',.6,0),'House Blue':('#2F4F7C',.6,0),
    'House Green':('#3F5A34',.7,0),'House Bone':('#CFC6AC',.7,0),'House Water':('#16323A',.1,0),'House Vat':('#C2304A',.3,1.6),'Estate Clock':('#FFB070',.5,1.8)})
PANEL,WOOD,BOARDS,PAPER,PLASTER,NURS,PAINT,CEIL,FLAGS,STONE,CLOTH,LINEN,GOLD,BLACK,MOON,FLAME,WAX,CHINA,MEAT,RED,BLUE,GREEN,BONE,VAT=['House '+n for n in 'Panel Wood Boards Paper Plaster Nursery Paint Ceiling Flags Stone Cloth Linen Gold Black Moon Flame Wax China Meat Red Blue Green Bone Vat'.split()]
IRON,EMB='Reborn Iron','Reborn Ember'
X=lambda x,y,z=0:V((x,-y,z))
PIECES={}; CUR=None
def piece(n):
    global CUR
    CUR=PIECES.setdefault(n,([],[],[],[]))
def mesh(m,P,F,smooth=False):
    A,B,M,Q=CUR; k=len(A); A+=[V(p) for p in P]
    for f in F: B.append(tuple(i+k for i in f)); M.append(m); Q.append(smooth)
def sheet(m,P,F,smooth=True): mesh(m,P,F,smooth); mesh(m,P,[f[::-1] for f in F],smooth)     # cloth and paper: seen from both sides
CUBE=[(3,2,1,0),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)]
def solidmesh(m,P):      # eight corners, faces turned outward whatever order they came in
    P=[V(p) for p in P]; c=sum(P,V())/8; F=[]
    for f in CUBE:
        n=(P[f[1]]-P[f[0]]).cross(P[f[2]]-P[f[0]]); F.append(f if n.dot(P[f[0]]-c)>0 else f[::-1])
    mesh(m,P,F)
# ---- things are built in a frame M: x to its right, y toward its back, z up; at(x,y,z,yaw) puts the frame on the plan
def at(x,y,z=0,yaw=0): return Matrix.Translation(X(x,y,z))@Matrix.Rotation(math.radians(yaw),4,'Z')
def box(M,x,y,z,a,b,c,m): solidmesh(m,[M@V(p) for p in((x,y,z),(a,y,z),(a,b,z),(x,b,z),(x,y,c),(a,y,c),(a,b,c),(x,b,c))])
def lathe(M,prof,m,n=12,smooth=True):
    P=[M@V((max(r,.001)*math.cos(2*pi*k/n),max(r,.001)*math.sin(2*pi*k/n),z)) for r,z in prof for k in range(n)]
    mesh(m,P,[(i*n+k,i*n+(k+1)%n,(i+1)*n+(k+1)%n,(i+1)*n+k) for i in range(len(prof)-1) for k in range(n)],smooth)
def tube(P,w,m,n=6):
    A=[];F=[];P=[V(p) for p in P]; u=None
    for i,p in enumerate(P):
        d=(P[min(i+1,len(P)-1)]-P[max(i-1,0)]).normalized(); u=d.cross(V((.31,.52,.79)) if u is None else u.cross(d)).normalized(); v=d.cross(u); r=w[i] if isinstance(w,(list,tuple)) else w
        A+=[p+(u*math.cos(2*pi*k/n)+v*math.sin(2*pi*k/n))*r for k in range(n)]
    for i in range(len(P)-1): F+=[(i*n+k,i*n+(k+1)%n,(i+1)*n+(k+1)%n,(i+1)*n+k) for k in range(n)]
    F+=[tuple(range(n))[::-1],tuple(range(len(A)-n,len(A)))]; mesh(m,A,F,True)
def ball(p,r,m,s=(1,1,1),n=10,M=Matrix()): lathe(M@Matrix.LocRotScale(V(p),None,V(s)),[(r*math.sin(pi*i/7),-r*math.cos(pi*i/7)) for i in range(8)],m,n)
# ================================================================ the plan (floor plan v2, in plan metres)
FLOORS=[('ground','the Ground Floor'),('upper','the Gallery Floor'),('top','the Top Floor'),('under','Under the House')]
#       floor id  name  x0 y0 x1 y1   height wall floor   windows(sides)
ROOMS=[(0,'drawing','the Drawing Room',0,0,14,14,4.6,'paper',BOARDS,'n'),(0,'music','the Music Room',0,14,14,29,4.6,'paper',BOARDS,'w'),(0,'hunt','the Hunt Room',0,29,14,44,4.6,'panel',BOARDS,'w'),
 (0,'passage','the Passage',14,2,24,8,4.2,'panel',BOARDS,''),(0,'cloak','the Cloakroom',14,8,24,16,4.2,'plaster',FLAGS,''),(0,'hall','the Entrance Hall',24,2,40,16,6.6,'panel',FLAGS,''),(0,'dining','the Dining Room',40,2,50,16,4.6,'paper',BOARDS,'n'),
 (0,'kitchen','the Kitchen',50,0,64,13,4.6,'plaster',FLAGS,'e'),(0,'larder','the Cold Larder',50,13,64,22,4.2,'plaster',FLAGS,''),(0,'servants',"the Servants' Hall",50,22,64,38,4.6,'plaster',BOARDS,'e'),(0,'chapel','the Chapel',6,53.2,9,0,7.0,'stone',FLAGS,'round'),
 (1,'master','the Master Bedroom',0,0,14,14,4.6,'paper',BOARDS,'n'),(1,'nursery','the Nursery',0,14,14,26,3.8,'nursery',BOARDS,'w'),(1,'dressing','the Dressing Rooms',0,26,14,44,4.6,'paper',BOARDS,'w'),(1,'gallery','the Portrait Gallery',14,2,50,10,5.6,'paper',BOARDS,'n'),
 (1,'linen','the Linen Room',14,10,24,16,4.2,'plaster',BOARDS,''),(1,'bay','the Window over the Court',24,10,40,16,5.6,'paper',BOARDS,'s'),(1,'sick','the Sickroom',50,0,64,18,4.6,'plaster',BOARDS,'e'),(1,'bath','the Bath',50,18,64,26,4.2,'plaster',FLAGS,''),(1,'backstair','the Back Stair',50,26,64,38,4.6,'plaster',BOARDS,'e'),
 (2,'map','the Map Room',0,0,14,14,4.6,'panel',BOARDS,'n'),(2,'still','the Still Room',0,14,14,28,5.2,'plaster',BOARDS,'w'),(2,'bridge','the Roof Bridge',3,28,9,44.2,4.2,'panel',BOARDS,'we'),(2,'clock','the Clock Room',6,53.2,9,0,9.0,'stone',BOARDS,'clock'),
 (2,'library','the Library',14,2,50,16,6.4,'panel',BOARDS,''),(2,'boxroom','the Box Room',50,0,64,14,4.2,'plaster',BOARDS,'e'),(2,'nursery2','the Nursery',50,14,64,26,3.8,'nursery',BOARDS,'e'),(2,'backstair3','the Back Stair',50,26,64,38,4.6,'plaster',BOARDS,'e'),
 (3,'stairfoot','the Hidden Stair',.6,0,5.4,14,4.6,'stone',FLAGS,''),(3,'wine','the Wine Cellar',0,14,14,30,4.6,'stone',FLAGS,''),(3,'tunnel','the Tunnel',14,20,20,24,4.0,'stone',FLAGS,''),(3,'work','the Workroom',20,12,50,34,5.2,'stone',FLAGS,''),
 (3,'neck','the Neck',50,16,60,20,4.0,'stone',FLAGS,''),(3,'water','the Still Water',60,10,82,28,7.5,'stone',FLAGS,''),(3,'way','the Long Step',71,28,75,41.4,4.2,'stone',FLAGS,''),(3,'ezra',"the Deep Room",74,56,14.5,0,9.0,'stone',FLAGS,'round'),
 (3,'welltunnel','the Well Tunnel',36,54,59.4,58,3.8,'stone',FLAGS,''),(3,'shaft','the Well Shaft',36,34,40,54,8.0,'stone',FLAGS,'')]
#       floor  x   y  along wide(m) kind      a door cuts every wall it lies on ('h' = in a wall running along x)
DOORS=[(0,32,16,'h',3.6,'front'),(0,24,5,'v',3,''),(0,24,12,'v',2.6,''),(0,14,5,'v',3,''),(0,7,14,'h',3,''),(0,7,29,'h',3,''),(0,6,44.1,'h',3,''),(0,40,9,'v',3.4,''),(0,50,7,'v',2.8,''),(0,57,13,'h',2.8,''),(0,57,22,'h',2.8,''),(0,50,31,'v',2.6,'shut'),
 (1,14,6,'v',3,''),(1,7,14,'h',2.6,''),(1,4.5,26,'h',2.6,''),(1,19,10,'h',2.6,''),(1,45,10,'h',2.2,'closet'),(1,50,6,'v',3,''),(1,57,18,'h',2.8,''),(1,55,26,'h',2.8,''),(1,32,10,'h',18.5,'wide'),
 (2,55,26,'h',2.8,''),(2,57,14,'h',2.6,''),(2,50,6,'v',3,''),(2,14,8,'v',3,''),(2,7,14,'h',3,''),(2,6,28,'h',3,''),(2,6,44.2,'h',3,''),
 (3,3,14,'h',3,''),(3,14,22,'v',3,''),(3,20,22,'v',3,''),(3,50,18,'v',3,'word'),(3,60,18,'v',3,''),(3,73,28,'h',3,''),(3,73,41.45,'h',3,''),(3,59.45,56,'v',3,''),(3,38,54,'h',3.4,'')]
DH=3.1                  # doors stand this tall: the camera follows you through
BY={r[1]:r for r in ROOMS}
class Room:
    def __init__(s,r):
        s.floor,s.id,s.name=r[:3]; s.h,s.wall,s.ground,s.win=r[7:]; s.round=s.win in('round','clock')
        if s.round: s.cx,s.cy,s.r=[v*S for v in r[3:6]]; s.x0,s.y0,s.x1,s.y1=s.cx-s.r,s.cy-s.r,s.cx+s.r,s.cy+s.r
        else: s.x0,s.y0,s.x1,s.y1=[v*S for v in r[3:7]]; s.cx,s.cy,s.r=(s.x0+s.x1)/2,(s.y0+s.y1)/2,0
        s.w,s.d=s.x1-s.x0,s.y1-s.y0
    def sides(s):        # (name, a, b, inward normal) on the plan
        if s.round:
            n=16 if s.r<15 else 24; P=[(s.cx+s.r/math.cos(pi/n)*math.sin(2*pi*(k+.5)/n),s.cy-s.r/math.cos(pi/n)*math.cos(2*pi*(k+.5)/n)) for k in range(-1,n)]
            return [(str(k),P[k],P[k+1],(-math.sin(2*pi*k/n),math.cos(2*pi*k/n))) for k in range(n)]
        a,b,c,d=s.x0,s.y0,s.x1,s.y1; return [('n',(a,b),(c,b),(0,1)),('s',(a,d),(c,d),(0,-1)),('w',(a,b),(a,d),(1,0)),('e',(c,b),(c,d),(-1,0))]
    def frame(s,side):   # (u along the wall, z, d into the room) -> point
        _,a,b,n=next(q for q in s.sides() if q[0]==side); L=math.dist(a,b); t=((b[0]-a[0])/L,(b[1]-a[1])/L)
        fr=lambda u,z,d=0:X(a[0]+t[0]*u+n[0]*d,a[1]+t[1]*u+n[1]*d,z); fr.L=L; fr.a,fr.t,fr.n=a,t,n; return fr
    def open(s,side):    # the doors in a wall: (u0,u1,kind)
        _,a,b,n=next(q for q in s.sides() if q[0]==side); L=math.dist(a,b); t=((b[0]-a[0])/L,(b[1]-a[1])/L); out=[]
        for f,x,y,o,w,k in DOORS:
            if f!=s.floor: continue
            x,y=x*S,y*S; u=(x-a[0])*t[0]+(y-a[1])*t[1]; off=abs((x-a[0])*n[0]+(y-a[1])*n[1])
            if off<.55 and -.1<u<L+.1 and abs(t[0] if o=='h' else t[1])>.9: out.append((u-w/2,u+w/2,k,off))
        return out
RM={r[1]:Room(r) for r in ROOMS}
SOLID,LIGHT,PLACE,PICT=[],[],[],[]
F=0
def solid(x0,y0,x1,y1,h,z=0,see=0): SOLID.append((F,min(x0,x1),min(y0,y1),max(x0,x1),max(y0,y1),z,h,see))
def block(M,x,y,a,b,h):   # the same, for a box in a frame
    P=[M@V(p) for p in((x,y,0),(a,y,0),(a,b,0),(x,b,0))]; solid(min(p.x for p in P),min(-p.y for p in P),max(p.x for p in P),max(-p.y for p in P),h)
def light(x,y,z,c='warm',rng=11,i=5,flick=1): LIGHT.append((F,x,y,z,c,rng,i,flick))
def place(n,x,y,face=0,z=0): PLACE.append((F,n,x,y,z,face))     # face: degrees on the plan, 0 = up the page, 90 = right
# ---------------------------------------------------------------- walls
T=.25
def slab(fr,u0,u1,z0,z1,d0,d1,m): solidmesh(m,[fr(u0,z0,d0),fr(u1,z0,d0),fr(u1,z0,d1),fr(u0,z0,d1),fr(u0,z1,d0),fr(u1,z1,d0),fr(u1,z1,d1),fr(u0,z1,d1)])
def face(fr,a,b,z0,z1,m):  # a wall seen from its own room only: the room behind it has its own, on the same line
    P=[fr(u,z,.01) for u,z in((a,z0),(b,z0),(b,z1),(a,z1))]; n=(P[1]-P[0]).cross(P[2]-P[0]); mesh(m,P,[(0,1,2,3) if n.dot(X(*fr.n))>0 else (3,2,1,0)])
STYLE={'paper':(PAPER,1.15,PANEL),'panel':(PANEL,1.15,PANEL),'plaster':(PLASTER,.9,PANEL),'nursery':(NURS,1.0,PAINT),'stone':(STONE,0,STONE)}
def curtain(fr,u,z,w,h,m=CLOTH):
    for s in(-1,1):
        A=[];n=14
        for zz in range(6):
            t=zz/5; pinch=1-.45*math.exp(-((t-.42)/.2)**2)
            for i in range(n): q=i/(n-1); A.append(fr(u+s*(w/2+.34-q*.66*pinch),(z+h+.3)*(1-t)+.04*t,.18+.05*math.sin(q*pi*7+t)))
        sheet(m,A,[(j*n+i,j*n+i+1,(j+1)*n+i+1,(j+1)*n+i) for j in range(5) for i in range(n-1)])
    tube([fr(u-w/2-.45,z+h+.32,.18),fr(u+w/2+.45,z+h+.32,.18)],.03,GOLD)
def pane(fr,u,z,w,h,m=MOON,drape=True):
    slab(fr,u-w/2,u+w/2,z,z+h,0,.03,m)
    for a,b in((u-w/2-.14,u-w/2),(u+w/2,u+w/2+.14)): slab(fr,a,b,z,z+h,0,.1,PANEL)
    slab(fr,u-w/2-.14,u+w/2+.14,z+h,z+h+.16,0,.12,PANEL); slab(fr,u-w/2-.2,u+w/2+.2,z-.1,z,0,.2,PANEL)
    for k in range(1,3): slab(fr,u-w/2+w*k/3-.025,u-w/2+w*k/3+.025,z,z+h,.03,.07,PANEL)
    for k in range(1,4): slab(fr,u-w/2,u+w/2,z+h*k/4-.025,z+h*k/4+.025,.03,.07,PANEL)
    if drape: curtain(fr,u,z,w,h)
def sconce(fr,u,z=2.15,lit=1):
    slab(fr,u-.06,u+.06,z-.25,z+.2,0,.03,GOLD)
    for s in(-1,1): tube([fr(u,z-.1,.03),fr(u+s*.07,z-.16,.13),fr(u+s*.12,z-.02,.18)],.014,GOLD,5); p=fr(u+s*.12,z-.02,.18); candle(Matrix.Translation(p),.16)
    if lit: p=fr(u,z+.35,.95); light(p.x,-p.y,p.z,'warm',11,4.6)     # well off the wall, or it burns a white spot
def candle(M,h=.2): lathe(M,[(.02,0),(.02,h),(.004,h+.01)],WAX,6); ball((0,0,h+.045),.016,FLAME,(1,1,2.4),6,M)
def root(fr,u,z,ang,L,w,seed,k=2):     # the Reborn's iron, creeping over a wall
    q=random.Random(seed)
    def go(x,y,a,L,w,k):
        P=[(x,y)]
        for i in range(6): a+=q.uniform(-.34,.34); x+=math.cos(a)*L/6; y+=math.sin(a)*L/6; P.append((x,max(y,.05)))
        wd=[max(w*(1-.12*i),.012) for i in range(7)]; tube([fr(p[0],p[1],.02+wd[i]*.5) for i,p in enumerate(P)],wd,IRON,5)
        if k==2: tube([fr(p[0],p[1],.02+wd[i]*1.45) for i,p in enumerate(P)][1:5],w*.12,EMB,4)
        if k:
            for j,s in((2,1),(4,-1),(5,1)): go(*P[j],a+s*q.uniform(.4,.95),L*q.uniform(.45,.7),w*.55,k-1)
    go(u,z,ang,L,w,k)
def shell(r):
    global F
    F=r.floor; m,wa,tr=STYLE[r.wall]; piece('Room_'+r.id); h=r.h
    # floor and ceiling
    hole=HOLES.get(r.id)
    if r.round:
        P=[q[1] for q in r.sides()]; n=len(P)
        for z0,z1,mm in((-.3,0,r.ground),(h,h+.3,CEIL)): mesh(mm,[X(*p,z0) for p in P]+[X(*p,z1) for p in P],[tuple(range(n)),tuple(range(2*n-1,n-1,-1))]+[(i,i+n,(i+1)%n+n,(i+1)%n) for i in range(n)])
    else:
        a,b,c,d=r.x0-T,r.y0-T,r.x1+T,r.y1+T
        if hole:
            p,q,s,t=[v*S for v in hole]; a,b,c,d=r.x0,r.y0,r.x1,r.y1
            for bx in((a,b,p,d),(s,b,c,d),(p,b,s,q),(p,t,s,d)):
                if bx[2]-bx[0]>.05 and bx[3]-bx[1]>.05: box(Matrix(),bx[0],-bx[3],-.3,bx[2],-bx[1],0,r.ground)
        elif r.id!='water': box(Matrix(),a+T,-d+T,-.3,c-T,-b-T,0,r.ground); box(Matrix(),a,-d,-.3,c,-b,-.006,r.ground)     # the lower lip fills a doorway between rooms that don't quite touch
        a,b,c,d=r.x0,r.y0,r.x1,r.y1; box(Matrix(),a,-d,h,c,-b,h+.3,CEIL)
        n=max(1,round((r.d if r.w<r.d else r.w)/3.2))
        for i in range(n):     # joists across the short way
            if r.w<r.d: y=r.y0+r.d*(i+.5)/n; box(Matrix(),a,-y-.14,h-.32,c,-y+.14,h,PANEL if r.wall!='stone' else STONE)
            else: x=r.x0+r.w*(i+.5)/n; box(Matrix(),x-.14,-d,h-.32,x+.14,-b,h,PANEL if r.wall!='stone' else STONE)
    for name,A,B,nn in r.sides():
        fr=r.frame(name); L=fr.L; O=r.open(name); us=sorted({0,L}|{min(max(u,0),L) for o in O for u in o[:2]}); base=-1.9 if r.id=='water' else 0
        for a,b in zip(us,us[1:]):
            if b-a<.02: continue
            o=next((o for o in O if o[0]<=a+.01 and o[1]>=b-.01),None); top=(h-.5 if o[2]=='wide' else DH) if o else base
            if h-top>.05: face(fr,a,b,top,h,m)
            if o:
                T0=-T if o[3]>.02 else 0
                for u,s in((a,1),(b,-1)): slab(fr,u-.12 if s>0 else u-.02,u+.02 if s>0 else u+.12,0,top+.14,T0,.09,tr)
                slab(fr,a-.12,b+.12,top,top+.2,T0,.11,tr)
            elif wa:
                slab(fr,a,b,0,wa,0,.03,tr); slab(fr,a,b,0,.2,0,.07,tr); slab(fr,a,b,wa-.07,wa,0,.09,tr)
                n=max(1,round((b-a)/1.1)); w=(b-a)/n
                for i in range(n+1): slab(fr,a+i*w-.05,a+i*w+.05,.2,wa-.07,.03,.055,tr)
                if r.wall=='panel':
                    for i in range(n+1): slab(fr,a+i*w-.05,a+i*w+.05,wa,h-.3,0,.04,tr)
                    slab(fr,a,b,2.7,2.8,0,.05,tr)
            else: slab(fr,a,b,base,base+.35 if base==0 else .35,0,.08,tr)
        if h: slab(fr,0,L,h-.22,h,0,.12,tr)
        # what is in the doorways that don't simply open
        for a,b,k,_ in O:
            if k in('front','shut','closet'):
                for s in((a,(a+b)/2-.01),((a+b)/2+.01,b)) if k=='front' else ((a,b),):
                    slab(fr,s[0],s[1],0,DH,-.18,-.08,WOOD)
                    for z0,z1 in((.25,1.3),(1.5,2.8)): slab(fr,s[0]+.2,s[1]-.2,z0,z1,-.08,-.04,PANEL)
                ball(fr((a+b)/2+(.2 if k=='front' else (b-a)*.36),1.15,0),.05,GOLD)
                p,q=fr(a,0,-.3),fr(b,0,.05); solid(p.x,-p.y,q.x,-q.y,DH)
        # light, and windows
        want=name in r.win and not r.round
        n=int(L//4.6) if want else 0
        busy=lambda u,g:any(o[0]-g<u<o[1]+g for o in O)
        for i in range(n):
            u=L*(i+.5)/n
            if busy(u,1.0) or r.id in('bridge',): continue
            w,z,hh=(1.5,.85,1.9) if r.wall=='nursery' else (1.4,1.0,min(2.7,h-1.9)); pane(fr,u,z,w,hh); p=fr(u,z+hh*.6,1.0)
            if i%2==0: light(p.x,-p.y,p.z,'moon',9,2.2,0)
        if r.id=='bridge' and name in 'we':
            for i in range(4): pane(fr,L*(i+.5)/4,.9,2.2,2.3,MOON,False)
            p=fr(L/2,2,1); light(p.x,-p.y,p.z,'moon',11,2.6,0)
        if r.wall in('paper','panel','plaster') and not want and name not in SKIP.get(r.id,''):
            n=max(1,round(L/8))
            for i in range(n):
                u=L*(i+.5)/n
                for du in(0,1.6,-1.6,2.6,-2.6):
                    if not busy(u+du,.6) and .4<u+du<L-.4: sconce(fr,u+du,2.15,1); break
SKIP={'gallery':'ns','library':'nsew','bay':'n','passage':'s','hall':'','dining':'we','kitchen':'n','master':'','map':''}
# stairwells going down: a hole in the floor (plan metres), entered from its low-y side
HOLES={'gallery':(34.4,5.4,39,10-.2),'backstair3':(58.6,30,63.8,37.8)}
for r in RM.values(): shell(r)
def fur(id):
    global F,Q
    Q=RM[id]; F=Q.floor; piece('Things_'+id); return Q
def flight(x0,x1,y0,y1,h,up_to,m=PANEL,stone=False):  # steps from y0 (the foot, or the top) toward y1, rising to h (or falling, h<0)
    n=max(6,int(abs(h)/.26)); s=1 if y1>y0 else -1
    for i in range(n):
        a,b=y0+(y1-y0)*i/n,y0+(y1-y0)*(i+1)/n; z=h*(i+1)/n if h>0 else h*i/n-.26
        lo=max(0,z-.9) if h>0 else z-.5; box(Matrix(),x0,-max(a,b),lo,x1,-min(a,b),z,STONE if stone else BOARDS)
        if not stone and h>0: box(Matrix(),x0-.12,-max(a,b),lo-.2 if lo else 0,x0,-min(a,b),z+.12,m); box(Matrix(),x1,-max(a,b),lo-.2 if lo else 0,x1+.12,-min(a,b),z+.12,m)
    if h>0 and not stone:
        for x in(x0-.06,x1+.06):
            tube([X(x,y0,1.0),X(x,y1,h+1.0)],.05,m); [tube([X(x,y0+(y1-y0)*k/9,h*k/9),X(x,y0+(y1-y0)*k/9,h*k/9+1.0)],.03,m,5) for k in range(10)]; lathe(at(x,y0),[(.11,0),(.11,1.05),(.15,1.1),(.08,1.2),(.11,1.32),(0,1.42)],m,8)
def rail(x0,y0,x1,y1):
    n=max(2,int(math.dist((x0,y0),(x1,y1))/.5)); tube([X(x0,y0,1),X(x1,y1,1)],.05,PANEL); [tube([X(x0+(x1-x0)*k/n,y0+(y1-y0)*k/n,0),X(x0+(x1-x0)*k/n,y0+(y1-y0)*k/n,1)],.028,PANEL,5) for k in range(n+1)]
# ---------------------------------------------------------------- furniture (real size)
def chair(M,seat=CLOTH,m=WOOD):
    for x in(-.22,.22): box(M,x-.03,-.25,0,x+.03,-.19,.45,m); box(M,x-.03,.2,0,x+.03,.26,1.3,m); ball((x,.23,1.35),.045,m,M=M,n=6)
    box(M,-.26,-.27,.42,.26,.26,.47,m); box(M,-.23,-.24,.47,.23,.2,.52,seat); box(M,-.19,.205,.65,.19,.25,1.2,m); box(M,-.15,.19,.7,.15,.21,1.14,seat)
def table(M,L,W,h=.78,m=WOOD,leg=.05):
    box(M,-L/2,-W/2,h-.07,L/2,W/2,h,m); [box(M,x-leg,y-leg,0,x+leg,y+leg,h-.07,m) for x in(-L/2+.12,L/2-.12) for y in(-W/2+.12,W/2-.12)]; block(M,-L/2,-W/2,L/2,W/2,h)
def cabinet(M,w,d,h,m=WOOD,doors=2):      # its back is on the frame's origin, its front toward -y
    M=M@Matrix.Translation((0,-d,0))
    box(M,-w/2,0,0,w/2,d,h,m); box(M,-w/2-.05,-.05,h,w/2+.05,d+.02,h+.06,m); block(M,-w/2,0,w/2,d,h)
    for i in range(doors): a=-w/2+w*i/doors; box(M,a+.05,-.03,.12,a+w/doors-.05,0,h-.08,PANEL); ball((a+w/doors-.12,-.05,h*.5),.025,GOLD,M=M,n=6)
def candelabra(M,arms=2,tall=.4):
    lathe(M,[(.09,0),(.03,.04),(.015,.12),(.03,.16),(.013,.2),(.013,tall),(.03,tall+.02)],GOLD,8); candle(M@Matrix.Translation((0,0,tall+.02)))
    for k in range(arms): a=pi*2*k/arms; p=V((.2*math.cos(a),.2*math.sin(a),tall-.02)); tube([M@V((0,0,.2)),M@V((p.x*.7,p.y*.7,.18)),M@p],.01,GOLD,5); candle(M@Matrix.Translation(p),.16)
def chandelier(x,y,h,z,r=1.1,n=8,lit=7):
    M=at(x,y,z); tube([M@V((0,0,0)),M@V((0,0,h-z))],.025,IRON,5); lathe(M,[(.05,-.3),(.16,-.15),(.05,0),(.12,.2),(.03,.35)],IRON,8)
    P=[M@V((r*math.cos(2*pi*k/16),r*math.sin(2*pi*k/16),0)) for k in range(17)]; tube(P,.035,IRON,5)
    for k in range(n): a=2*pi*k/n; q=V((r*math.cos(a),r*math.sin(a),0)); tube([M@V((0,0,-.1)),M@(q*.5+V((0,0,-.22))),M@q],.025,IRON,5); candle(M@Matrix.Translation(q+V((0,0,.04))),.2)
    if lit: light(x,y,z-.5,'warm',14,lit)
def bed(M,w=1.6,cover=CLOTH,posts=False,used=False):
    box(M,-w/2,-1.05,.25,w/2,1.05,.45,WOOD); box(M,-w/2+.05,-1,.45,w/2-.05,1,.62,LINEN); box(M,-w/2+.02,-1.02,.5,w/2-.02,.35,.68,cover); [box(M,x-w*.2,.6,.62,x+w*.2,.95,.78,LINEN) for x in((-w*.24,w*.24) if w>1.2 else (0,))]
    box(M,-w/2-.05,1.02,0,w/2+.05,1.12,1.5,WOOD); box(M,-w/2-.05,-1.12,0,w/2+.05,-1.04,.8,WOOD); block(M,-w/2-.05,-1.12,w/2+.05,1.12,.9)
    if posts:
        for x in(-w/2,w/2):
            for y in(-1.08,1.08): lathe(M@Matrix.Translation((x,y,0)),[(.06,0),(.05,.8),(.08,.9),(.045,1.2),(.045,2.5),(.08,2.6),(0,2.7)],WOOD,8)
        box(M,-w/2-.1,-1.18,2.5,w/2+.1,1.18,2.62,cover); [sheet(cover,[M@V(p) for p in((x,1.1,2.5),(x,.55,2.5),(x,.7,1.4),(x,.6,.1),(x,1.1,.1))],[(0,1,2,3,4)]) for x in(-w/2-.05,w/2+.05)]
def picture(id_or,side,u,z,w,h,face):
    r=RM[id_or]; fr=r.frame(side); f=.1
    for a,b,c,d in((u-w/2-f,u+w/2+f,z-f,z),(u-w/2-f,u+w/2+f,z+h,z+h+f),(u-w/2-f,u-w/2,z,z+h),(u+w/2,u+w/2+f,z,z+h)): slab(fr,a,b,c,d,0,.09,GOLD)
    slab(fr,u-w/2,u+w/2,z,z+h,0,.03,BLACK); p=fr(u,z+h/2,.045); PICT.append((r.floor,p.x,-p.y,p.z,fr.n[0],fr.n[1],w,h,face))
def shelves(M,w,h=3.0,full=.93):
    M=M@Matrix.Translation((0,-.36,0))
    box(M,-w/2,.32,0,w/2,.36,h,PANEL); [box(M,x-.03,0,0,x+.03,.36,h,WOOD) for x in(-w/2+.03,w/2-.03)]; block(M,-w/2,0,w/2,.36,h); n=int(h/.42)
    for i in range(n+1):
        z=.08+i*(h-.1)/n; box(M,-w/2,0,z-.03,w/2,.34,z,WOOD)
        if i==n: break
        x=-w/2+.08
        while x<w/2-.12:
            bw=R.uniform(.22,.6); bh=R.uniform(.22,.34)
            if x+bw>w/2-.06: break
            if R.random()<full: q=.06+R.uniform(0,.05); mesh(R.choice((RED,BLUE,GREEN,PANEL,CLOTH,WOOD,BLACK)),[M@V(p) for p in((x,q,z),(x+bw,q,z),(x+bw,q,z+bh),(x,q,z+bh),(x+bw,.3,z+bh),(x,.3,z+bh))],[(0,1,2,3),(3,2,4,5)])
            x+=bw+.01
def crate(M,s=.8): box(M,-s/2,-s/2,0,s/2,s/2,s,WOOD); [box(M,-s/2-.02,-s/2-.02,z,s/2+.02,s/2+.02,z+.08,PANEL) for z in(0,s-.08)]; block(M,-s/2,-s/2,s/2,s/2,s)
def barrel(M,s=1,lie=False):
    N=M@(Matrix.Translation((0,0,.42*s))@Matrix.Rotation(pi/2,4,'X')@Matrix.Translation((0,0,-.5*s)) if lie else Matrix()); lathe(N,[(0,0),(.32*s,0),(.41*s,.3*s),(.42*s,.5*s),(.41*s,.7*s),(.32*s,1.0*s),(0,1.0*s)],WOOD,12); [lathe(N,[(r_*s,z*s-.03),(r_*s+.012,z*s),(r_*s,z*s+.03)],IRON,12) for r_,z in((.375,.16),(.42,.42),(.42,.58),(.375,.84))]; block(M,-.42*s,-.5*s,.42*s,.5*s,.9*s)
def rug(x,y,w,d,m=CLOTH): box(Matrix(),x-w/2,-y-d/2,0,x+w/2,-y+d/2,.014,GOLD); box(Matrix(),x-w/2+.12,-y-d/2+.12,.01,x+w/2-.12,-y+d/2-.12,.02,m)
def hearth(fr,u,w=1.9,fire=True,deep=.5):
    for a,b in((u-w/2-.5,u-w/2),(u+w/2,u+w/2+.5)): slab(fr,a,b,0,1.7,0,deep,STONE)
    slab(fr,u-w/2-.5,u+w/2+.5,1.5,1.9,0,deep,STONE); slab(fr,u-w/2-.7,u+w/2+.7,1.9,2.02,0,deep+.12,STONE); slab(fr,u-w/2-.15,u+w/2+.15,2.02,4.0,0,deep*.7,PANEL); slab(fr,u-w/2,u+w/2,0,1.5,0,.02,BLACK)
    p,q=fr(u-w/2-.7,0,0),fr(u+w/2+.7,0,deep+.05); solid(p.x,-p.y,q.x,-q.y,4)
    if fire:
        for k in range(4): tube([fr(u-w*.3,.12+k*.05,.15+k*.06),fr(u+w*.3,.14+k*.05,.18+k*.05)],.06,IRON)
        for k in range(12): x=R.uniform(-.55,.55); hh=(.8-abs(x)*.8)*R.uniform(.5,1); tube([fr(u+x,.2,.25),fr(u+x+R.uniform(-.06,.06),.2+hh*.5,.27),fr(u+x+R.uniform(-.1,.1),.25+hh,.27)],[.07,.045,.003],FLAME,5)
        p=fr(u,.9,1.0); light(p.x,-p.y,p.z,'fire',12,8)
# ================================================================ the rooms
# ---- ground floor
r=fur('hall'); chandelier(r.cx-1.5,r.cy+1.5,r.h,4.6,1.4,10,9); rug(32*S,11.6*S,3.2,9); hx=35.6*S
flight(33.8*S,37.4*S,11.2*S,3*S,6.4,None); solid(33.7*S,3*S,37.5*S,11.0*S,6.5); place('stair_hall',hx,11.9*S,0); place('foot_hall',hx,12.6*S,180)
place('front',32*S,15.3*S,180); place('entry',32*S,14.0*S,0)
for x in(27,): cabinet(at(x*S,2*S+.02),2.4,.5,1); candelabra(at(x*S,2*S+.3,1.06)); 
fr=r.frame('w'); root(fr,1.2,.3,1.1,4.2,.17,3); root(r.frame('n'),13.5,5.8,-2.6,3.2,.14,5); [chair(at(24*S+.45,y*S,0,90)) for y in(8.2,9.2)]
picture('hall','n',2.8,2.0,1.3,1.7,'greeter_1'); picture('hall','e',2.0,2.0,1.2,1.6,'watch')
r=fur('drawing'); fr=r.frame('w'); place('hearth',.3,7.5*S,90); place('from_hearth',2.6,7.5*S,90)
hearth(fr,7.5*S,2.6,False,.7); rug(r.cx+.5,7.5*S,5,6); [chair(at(x,y,0,a)) for x,y,a in((r.cx-1.4,7.5*S-2.2,150),(r.cx-1.4,7.5*S+2.2,30))]
for y in(2.6,11.4): cabinet(at(14*S-.05,y*S,0,-90),2.2,.5,.95); candelabra(at(14*S-.3,y*S,1.0),2)
table(at(r.cx+3,r.y1-3,0,20),1.2,1.2,.7); candelabra(at(r.cx+3,r.y1-3,.7),4); light(r.cx+3,r.y1-3,1.9,'warm',9,4); root(fr,2.0,4.3,-1.2,3.2,.13,8); picture('drawing','e',14*S-3,1.9,1.2,1.6,'preacher')
r=fur('music')            # the piano that stops when you come in
M=at(r.cx+1.0,r.cy-1.0,0,200); place('piano',r.cx+1.0,r.cy-1.0)
PL=[(-.75,-.9),(.75,-.9),(.75,.1),(.45,.5),(.25,1.0),(-.2,1.25),(-.75,1.2)]; k=len(PL)
for z0,z1,mm,gr in((.62,.95,BLACK,1),(.95,.98,GOLD,.96)): mesh(mm,[M@V((x*gr,y*gr,z)) for z in(z0,z1) for x,y in PL],[tuple(range(k))[::-1],tuple(range(k,2*k))]+[(i,(i+1)%k,(i+1)%k+k,i+k) for i in range(k)])
LID=M@Matrix.Translation((-.75,0,.98))@Matrix.Rotation(math.radians(-38),4,'Y'); mesh(BLACK,[LID@V((x+.75,y,z)) for z in(0,.03) for x,y in PL],[tuple(range(k))[::-1],tuple(range(k,2*k))]+[(i,(i+1)%k,(i+1)%k+k,i+k) for i in range(k)]); tube([M@V((.55,.1,.98)),M@V((.35,.1,1.75))],.012,GOLD,5)
box(M,-.72,-1.12,.66,.72,-.88,.74,BLACK); box(M,-.66,-1.1,.74,.66,-.9,.765,CHINA); [box(M,-.63+i*.09,-1.0,.765,-.6+i*.09,-.9,.785,BLACK) for i in range(15) if i%7 not in(2,6)]
[lathe(M@Matrix.Translation((x,y,0)),[(.05,0),(.05,.1),(.08,.3),(.06,.62)],BLACK,8) for x,y in((-.6,-.7),(.6,-.7),(-.3,.9))]; block(M,-.8,-1.15,.8,1.25,1.2); box(M,-.45,-1.75,.42,.45,-1.4,.5,CLOTH); [box(M,x-.03,y-.03,0,x+.03,y+.03,.42,BLACK) for x in(-.4,.4) for y in(-1.7,-1.45)]
candelabra(M@Matrix.Translation((.55,-.75,.98)),2,.25); light(r.cx+1.0,r.cy-1.4,2.2,'warm',11,6); rug(r.cx+1,r.cy-1,5.5,5.5)
for i in range(7): chair(at(r.x0+2.6+(i%4)*1.1,r.y1-3.2-1.3*(i//4),0,180+R.uniform(-9,9)))
M=at(r.x1-1.6,r.y1-2.2,0,30); tube([M@V(p) for p in((0,0,.1),(-.05,0,1.2),(.1,0,1.75),(.45,0,1.6),(.75,0,1.35))],[.06,.05,.06,.05,.05],GOLD); tube([M@V((0,0,.12)),M@V((.4,0,.5)),M@V((.75,0,1.35))],[.13,.11,.05],WOOD); [tube([M@V((.08+.07*i,0,.2+.075*i)),M@V((.05+.08*i,0,1.72-.035*i))],.004,GOLD,4) for i in range(8)]; block(M,-.2,-.2,.8,.2,1.8)
picture('music','e',3.2,1.8,1.1,1.45,'waker2'); root(r.frame('s'),1.5,4.2,-.9,3.0,.12,15)
r=fur('hunt')            # trophies of animals nobody has met
hearth(r.frame('e'),r.d*.62,2.0,True); rug(r.cx+1.5,r.y0+r.d*.62,4,4.5,GREEN); [chair(at(r.x1-3.6,r.y0+r.d*.62+s*1.6,0,-90+s*30),RED) for s in(-1,1)]
def trophy(fr,u,z,kind,sc=1.0):
    pl=[(0,-.5),(.32,-.2),(.36,.2),(.2,.45),(-.2,.45),(-.36,.2),(-.32,-.2)]; n=len(pl); mesh(WOOD,[fr(u+a*sc*(1 if j else 1),z+b*sc,d) for j,d in enumerate((0,.07)) for a,b in pl],[tuple(range(n)),tuple(range(2*n-1,n-1,-1))]+[(i,i+n,(i+1)%n+n,(i+1)%n) for i in range(n)])
    p=lambda a,b,d:fr(u+a*sc,z+b*sc,d*sc); fur_={'six':GREEN,'horn':WOOD,'long':BLUE,'jaw':BONE,'crown':PANEL}[kind]
    tube([p(0,-.15,.05),p(0,.0,.35),p(0,.22,.55)],[.2*sc,.17*sc,.15*sc],fur_,9); tube([p(0,.26,.5),p(0,.2,.72),p(0,.1,.98 if kind!='long' else 1.35)],[.16*sc,.13*sc,.07*sc],fur_,9)
    for s in(-1,1):
        for j in range(3 if kind=='six' else 1): ball(p(s*(.115-.012*j),.27-.05*j,.66+.09*j),.022*sc,EMB if kind=='six' else BLACK,n=6)
        tube([p(s*.12,.34,.46),p(s*.3,.42,.42),p(s*.38,.36,.4)],[.03*sc,.05*sc,.004],fur_,5)
        if kind in('horn','crown'):
            H=[p(s*(.07+.05*t),.36+.16*t,.5-.03*t+(.05*math.sin(t*2) if kind=='horn' else 0)) for t in range(7)]; tube(H,[.045*sc*(1-t/7.5) for t in range(7)],BONE,5)
            for t in(2,4,5): tube([H[t],H[t]+(p(s*.2,.22,.1)-p(0,0,0))*(.8 if kind=='crown' else .4)],[.022*sc,.003],BONE,4)
        if kind=='jaw': tube([p(s*.07,.06,.8),p(s*.12,.2,.95),p(s*.09,.36,.98)],[.025*sc,.02*sc,.003],BONE,5); tube([p(s*.05,.1,.95),p(s*.07,-.12,1.02)],[.02*sc,.003],BONE,5)
    if kind=='horn': tube([p(0,.32,.62),p(0,.5,.9),p(0,.85,1.05)],[.04*sc,.03*sc,.004],BONE,6)
fr=r.frame('n'); [trophy(fr,u,2.6,k_,sc) for u,k_,sc in((2.4,'crown',1.25),(12.6,'six',1.15),(15.4,'horn',1.1))]; fr=r.frame('s'); [trophy(fr,u,2.7,k_,sc) for u,k_,sc in((2.8,'jaw',1.3),(12.4,'long',1.2),(15.6,'crown',1.0))]; fr=r.frame('e'); trophy(fr,3.0,2.6,'six',1.4); trophy(fr,16.8,2.6,'horn',1.0); place('trophies',r.cx,r.cy)
M=at(r.cx-3,r.cy+1,0,8); table(M,3.2,1.5,.8); [box(M,-1.1+i*.7,-.3,.8,-.9+i*.7,.35,.83,m) for i,m in enumerate((BONE,LINEN,BONE,RED))]; candelabra(M@Matrix.Translation((1.2,.2,.8)),2); light(r.cx-2,r.cy+1,2.1,'warm',9,4)
r=fur('passage'); rug(r.cx,r.cy,11,1.8); picture('passage','n',6.2,1.7,1,1.3,'trader')
r=fur('cloak')           # the safe room, with its stone
place('stone',r.cx+1.2,r.y1-2.6); fr=r.frame('n')
for w_,u0 in(('w',2.0),('w',7.6)):
    fr=r.frame(w_); slab(fr,u0-1.3,u0+1.3,1.7,1.82,0,.06,WOOD)
    for i in range(5):
        u=u0-1.1+i*.55; tube([fr(u,1.76,.06),fr(u,1.72,.18),fr(u,1.8,.2)],.015,IRON,5)
        if i!=3: m=(CLOTH,BLACK,PANEL,GREEN,RED)[(i+(u0>5))%5]; mesh(m,[fr(u+a,z,d) for z,w,dd in((1.74,.05,.1),(1.5,.2,.16),(.55,.24,.2)) for a,d in((-w,.03),(w,.03),(w*.8,.03+dd),(-w*.8,.03+dd))],[(j*4+q,j*4+(q+1)%4,j*4+4+(q+1)%4,j*4+4+q) for j in(0,1) for q in range(4)]+[(8,9,10,11)])
cabinet(at(r.x1-2,r.y1-.02,0,180),2.6,.0+.45,.5,WOOD,3); lathe(at(r.x0+.7,r.y1-.7),[(.2,0),(.22,.6),(.24,.62)],IRON,10); [tube([at(r.x0+.7+a,r.y1-.7+b)@V((0,0,.1)),at(r.x0+.7+a*2,r.y1-.7+b*2)@V((0,0,1.05))],.02,m,5) for a,b,m in((.05,.05,BLACK),(-.06,.03,WOOD),(0,-.06,CLOTH))]
r=fur('dining')          # laid for eleven, and one more
TX,TY=r.cx,r.cy+1.0; TL=10.0; box(at(TX,TY),-.9,-TL/2,.72,.9,TL/2,.78,WOOD); block(at(TX,TY),-.9,-TL/2,.9,TL/2,.9); box(at(TX,TY),-.95,-TL/2-.05,.78,.95,TL/2+.05,.792,LINEN); [box(at(TX,TY),s*.95-.012,-TL/2-.05,.45,s*.95+.012,TL/2+.05,.79,LINEN) for s in(-1,1)]; [box(at(TX,TY),-.95,s*(TL/2+.05)-.012,.45,.95,s*(TL/2+.05)+.012,.79,LINEN) for s in(-1,1)]; box(at(TX,TY),-.25,-TL/2,.792,.25,TL/2,.8,CLOTH)
[box(at(TX,TY),x-.07,y-.07,0,x+.07,y+.07,.72,WOOD) for x in(-.6,.6) for y in(-4,0,4)]
def setting(x,y):
    M=at(x,y,.795); lathe(M,[(0,.004),(.09,.004),(.15,.022),(.145,.028),(.09,.012),(0,.012)],CHINA,14); ball((-.03,.02,.035),.04,MEAT,(1.3,1,.6),6,M); ball((.05,-.02,.03),.03,GREEN,n=6,M=M); lathe(M@Matrix.Translation((.2,.12,0)),[(.035,0),(.006,.012),(.006,.09),(.04,.13),(.038,.2)],GOLD,8)
for i in range(5):
    for s in(-1,1): y=TY-3.7+i*1.85; setting(TX+s*.65,y); chair(at(TX+s*1.35,y+R.uniform(-.04,.04),0,-s*90+R.uniform(-6,6)))
chair(at(TX,TY-TL/2-.55,0,180)); setting(TX,TY-TL/2+.35); setting(TX,TY+TL/2-.35); chair(at(TX+.35,TY+TL/2+.75,0,25),RED); place('card',TX,TY+TL/2-.68,180,.8)
for y in(-3.0,.1,3.1): candelabra(at(TX,TY+y,.8),4); 
light(TX,TY-2.6,2.2,'warm',11,6); light(TX,TY+2.6,2.2,'warm',11,6)
for y,m in((-1.5,MEAT),(1.6,MEAT)): lathe(at(TX,TY+y,.8),[(0,.01),(.3,.03),(.32,.045),(.2,.02)],GOLD,14); ball((0,0,.16),.17,m,(1,1.45,.8),10,at(TX,TY+y,.8))
for k in range(6): ball((R.uniform(-.1,.1),R.uniform(-.12,.12),.07),.045,RED,n=6,M=at(TX,TY+.9,.8)); lathe(at(TX,TY-2.2,.8),[(0,0),(.17,0),(.19,.06),(0,.1)],WAX,12)
hearth(r.frame('e'),r.d-3.6,1.8,True); cabinet(at(r.x0+.02,r.y1-4.2,0,90),3,.5,1); picture('dining','w',r.d-4.2,1.8,1.1,1.4,'dana'); picture('dining','w',3.2,1.8,1,1.3,'elder'); picture('dining','e',2.6,1.9,1.0,1.3,'fisher')
r=fur('kitchen'); fr=r.frame('n'); hearth(fr,r.w/2,3.4,True,.8); M=at(r.cx,r.cy+.6); table(M,4.2,1.5,.9,WOOD,.08)
[ball((x,y,1.0),.12,m,(1,1.4,.8),8,M) for x,y,m in((-1.4,.2,MEAT),(-.6,-.3,LINEN),(.5,.2,GREEN))]; box(M,1.0,-.2,.9,1.5,.3,.93,PANEL); box(M,1.1,0,.93,1.45,.03,1.05,CHINA)
tube([X(r.cx-2.2,r.cy+.6,2.9),X(r.cx+2.2,r.cy+.6,2.9)],.04,IRON)
for i in range(9): x=r.cx-2+i*.5; tube([X(x,r.cy+.6,2.9),X(x,r.cy+.6,2.55)],.01,IRON,4); (lathe(at(x,r.cy+.6,2.2),[(0,0),(.14,.02),(.17,.2),(.18,.2)],GOLD if i%2 else IRON,10) if i%3 else tube([X(x,r.cy+.6,2.55),X(x,r.cy+.6,2.3),X(x,r.cy+.6,2.0)],[.03,.12,.09],MEAT,7))
light(r.cx,r.cy+2,2.6,'warm',11,5); cabinet(at(r.x0+.02,r.y1-2.4,0,90),2.4,.6,1.9); cabinet(at(r.x1-.02,r.y0+3,0,-90),2.6,.6,1); [barrel(at(r.x1-1+a,r.y1-1+b)) for a,b in((0,0),(-1,.1))]; crate(at(r.x1-.8,r.y1-2.3,0,12))
r=fur('larder'); 
for x in(-6,-3.3,3.3,6): shelves(at(r.cx+x,r.y0+.02),2.2,2.2,.0); [lathe(at(r.cx+x-.8+i*.4,r.y0+.25,.08+j*.42),[(0,0),(.09,0),(.1,.16),(.06,.22),(.07,.25),(0,.25)],(CHINA,GREEN,RED)[(i+j)%3],7) for i in range(5) for j in range(0,5) if R.random()<.6]
for i in range(5):       # what hangs here is wrapped, and long
    x=r.x0+3+i*2.9; y=r.y1-2.6-(i%2)*1.1; tube([X(x,y,r.h),X(x,y,2.5)],.012,IRON,4); tube([X(x,y,2.5),X(x,y,2.1),X(x+.04,y,1.3),X(x,y,.6)],[.05,.24,.27,.1],LINEN,9); [tube([X(x+.27*math.cos(a),y+.27*math.sin(a),z) for a in [k*pi/4 for k in range(9)]],.015,PANEL,4) for z in(1.8,1.3,.95)]; solid(x-.25,y-.25,x+.25,y+.25,2.4)
r=fur('servants'); 
for s in(-1,1): M=at(r.cx,r.cy+s*3.4); table(M,5.5,1.0); [box(M,-2.6,q*.95-.16,.4,2.6,q*.95+.16,.46,WOOD) for q in(-1,1)]; [lathe(M@Matrix.Translation((-2+i*1.0,.2*(-1)**i,.78)),[(.06,0),(.1,.05),(.1,.06),(0,.02)],WOOD,8) for i in range(5)]; candelabra(M@Matrix.Translation((.4,0,.78)),0,.12); light(r.cx,r.cy+s*3.4,2.1,'warm',10,4)
fr=r.frame('s'); slab(fr,3,13,2.6,2.9,0,.06,WOOD); [ (tube([fr(3.7+i*.95,2.75,.05),fr(3.7+i*.95,2.7,.3)],.015,IRON,4), lathe(Matrix.Translation(fr(3.7+i*.95,2.42,.3)),[(.1,0),(.07,.12),(.03,.2),(0,.22)],GOLD,8)) for i in range(10)]; place('bells',r.cx,r.y1-2)
r=fur('chapel')          # under the clock: the hatch drops you here
place('from_hatch',r.cx+2.5,r.cy-2,0); M=at(r.cx,r.cy+7.6); box(M,-1.4,-.5,0,1.4,.5,1.05,STONE); box(M,-1.6,-.65,1.05,1.6,.65,1.15,STONE); block(M,-1.6,-.65,1.6,.65,1.2); [candelabra(M@Matrix.Translation((x,0,1.15)),4) for x in(-1.1,1.1)]; light(r.cx,r.cy+6.4,2.6,'fire',13,7)
for a in range(16): t=a*pi/8; tube([M@V((.95*math.cos(t),.3,3.2+.95*math.sin(t))),M@V((.95*math.cos(t+pi/8),.3,3.2+.95*math.sin(t+pi/8)))],.07,IRON); 
ball((-.28,.25,3.3),.12,EMB,(1.4,.6,.7),8,M); ball((.28,.25,3.3),.12,EMB,(1.4,.6,.7),8,M)
for i in range(4):
    for s in(-1,1): M=at(r.cx+s*3.6,r.cy-4.6+i*2.3); box(M,-1.7,-.2,.42,1.7,.25,.5,WOOD); box(M,-1.7,-.3,0,1.7,-.22,1.0,WOOD); [box(M,q*1.7-.05,-.3,0,q*1.7+.05,.28,.9,PANEL) for q in(-1,1)]; block(M,-1.75,-.3,1.75,.25,1.0)
[root(r.frame(str(k)),2.0,.1,1.4+.2*(k%3-1),6.5,.24,20+k) for k in(3,6,10,13)]; [light(r.cx+7.5*math.sin(a),r.cy-7.5*math.cos(a),2.4,'warm',10,3.6) for a in(1.4,-1.4)]
# ---- the gallery floor
r=fur('gallery'); rug(r.cx,(2+1.9)*S,40,2.0); h0=HOLES['gallery']; x0,y0,x1,y1=[v*S for v in h0]
flight(x0+.1,x1-.1,y0,y1,-3.4,None); rail(x0,y0,x0,y1); rail(x1,y0,x1,y1); rail(x0,y1,x1,y1); solid(x0,y0+.35,x1,y1,1.1,0,1); solid(x0,y0,x1,y0+.4,.9,0,1); place('stair_upper',(x0+x1)/2,y0-.3,0); place('foot_upper',(x0+x1)/2,y0-1.6,270)
[box(Matrix(),a,-d,-3.6,b,-c,-.02,BLACK) for a,b,c,d in((x0-.05,x0+.02,y0,y1),(x1-.02,x1+.05,y0,y1),(x0,x1,y1-.02,y1+.05))]; box(Matrix(),x0,-y1,-3.7,x1,-y0,-3.6,BLACK)
FACES=['elder','fisher','waker1','tinkerer','greeter_1','trader','preacher','waker3','waker5','greeter_2','dana','greeter_3','watch','builder','waker2','waker4']
fr=r.frame('n')
SW=r.w; n=int(SW//4.6)
for i in range(n-1): u=SW*(i+1)/n; picture('gallery','n',u,1.6,1.25,1.65,FACES[i%16]); (sconce(fr,u+.0-1.05,2.2,0) if i%2 else None)
fr=r.frame('s'); 
for i,u in enumerate((2.6,9.6,34.6,43)): picture('gallery','s',u,1.55,1.35,1.8,FACES[(i+9)%16])
[sconce(r.frame('s'),u) for u in(11.2,33.2)]; [chandelier(r.x0+f*SW,r.y0+3.6,r.h,3.9,.8,6,6) for f in(.14,.4,.86)]; root(r.frame('e'),8.6,5.2,-2.4,4.2,.17,4); root(r.frame('w'),1.0,5.0,-1.0,3.8,.15,12); place('gallery',r.cx,r.y0+3)
r=fur('bay'); fr=r.frame('s'); [chair(at(r.x0+a,r.y1-1.4,0,0+b)) for a,b in((4,170),(9.6,190),(15,175))]; box(at(r.cx,r.y1-.55),-7,-.4,0,7,.4,.45,WOOD); box(at(r.cx,r.y1-.55),-7,-.38,.45,7,.38,.52,CLOTH); block(at(r.cx,r.y1-.55),-7,-.4,7,.4,.5)
r=fur('master'); bed(at(r.x0+3.0,r.cy-1.5,0,90),2.0,CLOTH,True); cabinet(at(r.x0+3,r.y1-.02,0,180),2.4,.65,2.3); hearth(r.frame('e'),r.d-3.4,1.8,True); rug(r.cx,r.cy,5,5); table(at(r.cx+4.5,r.y0+1.6),1.5,.7); chair(at(r.cx+4.5,r.y0+2.4,0,0)); picture('master','w',r.d-2.6,1.8,1.1,1.45,'greeter_2'); chair(at(r.x1-3.2,r.y1-5,0,-50)); [candelabra(at(x,y,.78),2,.2) for x,y in((r.cx+5,r.y0+1.6),)]
def nursery(id,win):
    r=fur(id); fr=r.frame(win); rug(r.cx,r.cy,4.4,4.4,BLUE); s=1 if win=='w' else -1
    # cot and mobile, dolls' house, drawers: the same in both rooms. The ball, the horse and the doll's chair are not drawn: they move.
    cx,cy=r.cx+s*5.2,r.cy-4.2; 
    for z in(.35,.95): [tube([X(cx-.6,cy+q*.42,z),X(cx+.6,cy+q*.42,z)],.024,PAINT,5) for q in(-1,1)]; [tube([X(cx+q*.6,cy-.42,z),X(cx+q*.6,cy+.42,z)],.024,PAINT,5) for q in(-1,1)]
    for i in range(11): x=cx-.6+.12*i; [tube([X(x,cy+q*.42,.35),X(x,cy+q*.42,.95)],.011,PAINT,4) for q in(-1,1)]
    [lathe(at(cx+a*.6,cy+b*.42),[(.03,0),(.03,1.02),(.045,1.06),(0,1.12)],PAINT,6) for a in(-1,1) for b in(-1,1)]; box(at(cx,cy),-.56,-.38,.4,.56,.38,.52,LINEN); box(at(cx,cy),-.3,-.39,.5,.57,.39,.56,BLUE); solid(cx-.65,cy-.47,cx+.65,cy+.47,1)
    tube([X(cx,cy,r.h),X(cx,cy,2.12)],.006,GOLD,4)
    for k in range(6): a=k*pi/3; p=X(cx+.36*math.cos(a),cy+.36*math.sin(a),2.12); tube([X(cx,cy,2.14),p],.008,GOLD,4); ball(p-V((0,0,.25+.08*(k%3))),.06,GOLD,(1,.3,1),6); tube([p,p-V((0,0,.25+.08*(k%3)))],.004,LINEN,4)
    M=at(r.cx+s*5.6,r.cy+4.6,0,90 if s<0 else -90); box(M,-.7,-.35,0,.7,.35,.55,WOOD); block(M,-.7,-.35,.7,.35,1.2); D=M@Matrix.Translation((0,0,.55)); box(D,-.5,-.2,0,.5,.2,.42,STONE); mesh(IRON,[D@V(p) for p in((-.54,-.24,.42),(.54,-.24,.42),(.54,.24,.42),(-.54,.24,.42),(-.54,0,.68),(.54,0,.68))],[(0,1,5,4),(2,3,4,5),(0,4,3),(1,2,5),(0,3,2,1)]); lathe(D@Matrix.Translation((-.56,-.12,0)),[(.12,0),(.12,.72),(.135,.73),(.0,.98)],STONE,10); [box(D,x-.035,-.215,z,x+.035,-.2,z+.1,FLAME if (x,z)==(.18,.25) else BLACK) for x in(-.3,-.06,.18,.4) for z in(.06,.25)]
    cabinet(at(r.cx-s*1.8,r.y0+.02),1.6,.5,.85,PAINT,3); lathe(at(r.cx-s*1.8,r.y0+.3,.91),[(.07,0),(.02,.05),(.015,.24)],GOLD,8); lathe(at(r.cx-s*1.8,r.y0+.3,1.1),[(.17,0),(.1,.22)],FLAME,10); light(r.cx-s*1.8,r.y0+.8,1.5,'warm',9,4); light(r.cx,r.cy,2.9,'moon',10,2.4,0)
    [box(at(r.cx-s*3+a,r.cy-2.4+b,z,t),-.07,-.07,0,.07,.07,.14,m) for a,b,z,t,m in((0,0,0,20,RED),(.22,.12,0,-15,BLUE),(.1,.06,.14,40,GOLD),(-.35,.3,0,60,GREEN),(.45,-.25,0,8,GOLD))]; fr=r.frame('n'); picture(id,'n',r.w-3,1.7,.55,.7,'waker4'); picture(id,'n',3,1.7,.55,.7,'greeter_3')
    place(id,r.cx,r.cy)
nursery('nursery','w')
r=fur('dressing'); [cabinet(at(r.x1-.02,r.y0+2.4+i*3.4,0,-90),2.8,.65,2.4) for i in range(5)]; rug(r.cx-1,r.cy,4,12)
for y in(5,11,17): M=at(r.cx-2,r.y0+y,0,60+y*7); box(M,-.55,-.04,.2,.55,.04,2.1,WOOD); box(M,-.46,-.05,.3,.46,-.041,2.0,CHINA); box(M,-.6,-.35,0,.6,.35,.08,WOOD); block(M,-.55,-.2,.55,.2,2)      # tall glasses
for y in(8,14.4): M=at(r.cx+1.5,r.y0+y); lathe(M,[(.24,0),(.04,.06),(.04,.95),(.2,1.0),(.24,1.25),(.2,1.45),(.07,1.55),(.06,1.65),(0,1.66)],CLOTH if y>10 else GREEN,10); block(M,-.2,-.2,.2,.2,1.6)
r=fur('linen'); [shelves(at(x,r.y1-.02,0,180),2.6,2.4,0) for x in(r.x0+1.6,r.x0+4.6,r.x0+7.6,r.x0+10.6)]; [box(at(r.x0+.5+i*.52,r.y1-.23,.08+j*.46),-.2,-.12,0,.2,.12,.12+.05*(i%4),LINEN if (i+j)%5 else CLOTH) for i in range(22) for j in range(4) if i%6 and R.random()<.8]; crate(at(r.x0+1.2,r.y0+1.6),.9)
r=fur('sick'); [bed(at(r.x0+1.3 if i<4 else r.x1-1.3,r.y0+6.8+(i%4)*3.4 if i<4 else r.y0+3.0+(i%4)*5.4,0,90 if i<4 else -90),1.0,LINEN) for i in range(8) if i not in(3,)]
for i in range(3): M=at(r.x0+4.0,r.y0+8.6+i*3.4,0,90); [tube([M@V((x,0,0)),M@V((x,0,1.9))],.02,IRON,4) for x in(-.9,0,.9)]; sheet(LINEN,[M@V((-.9+.15*k,.04*math.sin(k*1.6),z)) for z in(1.85,.3) for k in range(13)],[(k,k+1,k+14,k+13) for k in range(12)])
M=at(r.cx+1,r.cy-2); table(M,1.8,.8,.85); [lathe(M@Matrix.Translation((-.6+i*.3,.1*(-1)**i,.85)),[(.05,0),(.05,.14),(.02,.18),(.02,.24)],(GREEN,VAT,CHINA)[i%3],8) for i in range(5)]; light(r.cx+1,r.cy-2,2.2,'warm',11,4)
r=fur('bath'); M=at(r.cx+2.5,r.cy+.6,0,90)
P=[(-.95,.38),(-.5,.45),(.5,.45),(.95,.38),(1.05,0),(.95,-.38),(.5,-.45),(-.5,-.45),(-.95,-.38),(-1.05,0)]; k=10; mesh(CHINA,[M@V((x*f,y*f,z)) for f,z in((.7,.12),(1,.62),(1.05,.66),(.93,.64),(.65,.2)) for x,y in P],[(j*k+i,j*k+(i+1)%k,(j+1)*k+(i+1)%k,(j+1)*k+i) for j in range(4) for i in range(k)]+[tuple(range(k))[::-1]]); mesh(BLACK,[M@V((x*.9,y*.9,.5)) for x,y in P],[tuple(range(k))[::-1],tuple(range(k))]); block(M,-1.05,-.45,1.05,.45,.7)      # it is full, and black
cabinet(at(r.x0+.02,r.cy,0,90),1.6,.5,.9,PAINT); lathe(at(r.x0+.3,r.cy,.96),[(.08,0),(.2,.1),(.21,.11),(.05,.03)],CHINA,12); slab(r.frame('w'),r.d/2-.4,r.d/2+.4,1.3,2.3,0,.04,GOLD); slab(r.frame('w'),r.d/2-.34,r.d/2+.34,1.36,2.24,.04,.05,CHINA)
r=fur('backstair'); flight(58.8*S,63.6*S,30*S,37.8*S,4.5,None); solid(58.7*S,30.1*S,63.7*S,37.8*S,4.6); place('stair_back',61.2*S,29.2*S,180); place('foot_back',60.4*S,27.9*S,270); [crate(at(r.x0+1+a,r.y1-1.2+b,0,t),q) for a,b,t,q in((0,0,5,.9),(1.2,.1,20,.7),(.1,-1.2,40,.6))]
# ---- the top floor
r=fur('backstair3'); h0=HOLES['backstair3']; x0,y0,x1,y1=[v*S for v in h0]; flight(x0+.1,x1-.1,y0,y1,-3.4,None); rail(x0,y0,x0,y1); solid(x0,y0+.35,x1,y1,1.1,0,1); solid(x0,y0,x1,y0+.4,.9,0,1); place('stair_top',(x0+x1)/2,y0-.3,0); place('foot_top',(x0+x1)/2-1.4,y0-2.0,270)
[box(Matrix(),a,-d,-3.6,b,-c,-.02,BLACK) for a,b,c,d in((x0-.05,x0+.02,y0,y1),(x1-.02,x1+.05,y0,y1),(x0,x1,y1-.02,y1+.05))]; box(Matrix(),x0,-y1,-3.7,x1,-y0,-3.6,BLACK)
nursery('nursery2','e')
r=fur('boxroom'); [crate(at(r.x0+x,r.y0+y,z,t),q) for x,y,z,t,q in((2,2,0,5,1.1),(3.3,2.2,0,20,.8),(2,2,1.1,30,.8),(13,2.6,0,8,1.2),(14.4,4,0,-12,.9),(3,12,0,14,1.1),(14.5,14.5,0,3,1.2),(13.2,14.4,0,22,.8),(8.4,8,0,33,1.0))]; [cabinet(at(r.x0+.02,r.y0+12.5,0,90),1.8,.6,2.2),bed(at(r.x1-6,r.y0+1.9,0,90),1.0,LINEN)]
M=at(r.cx-1.5,r.cy+4,0,30); lathe(M,[(.25,0),(.04,.08),(.04,.9),(.21,1.0),(.25,1.25),(.2,1.5),(.06,1.6),(0,1.62)],LINEN,10); block(M,-.2,-.2,.2,.2,1.5)
r=fur('library'); L=r.w     # the Librarian's: shelves in rows with ways between, his desk in the middle
for side in('n','s'):
    fr=r.frame(side); O=r.open(side); 
    for i in range(int(L//2.5)): u=1.25+i*2.5+(L%2.5)/2; p=fr(u,0,.02); shelves(at(p.x,-p.y,0,180 if side=='s' else 0),2.45,4.2)
for i in range(9):
    if i==4: continue
    x=r.x0+3.6+i*4.7
    for y in(r.y0+4.6,r.y1-4.6): shelves(at(x-.0,y,0,90),4.4,3.0); shelves(at(x,y,0,-90),4.4,3.0)
M=at(r.cx,r.cy-1.6,0,0); table(M,2.6,1.2,.82,WOOD,.09); chair(at(r.cx,r.cy-2.9,0,180),CLOTH); [box(M,-1+i*.32,-.2,.82+.05*j,-.75+i*.32,.15,.865+.05*j,(RED,BLUE,GREEN,PANEL)[(i+j)%4]) for i in range(3) for j in range(3)]; candelabra(M@Matrix.Translation((.9,.2,.82)),4); light(r.cx,r.cy-1.0,2.3,'warm',12,6); place('librarian',r.cx,r.cy+.6,0)
[chandelier(r.x0+f*L,r.cy,r.h,4.6,1.2,8,8) for f in(.12,.33,.67,.88)]; rug(r.cx,r.cy,L-6,2.4)
r=fur('map'); M=at(r.cx,r.cy); table(M,4.4,2.6,.85,WOOD,.1); box(M,-2.1,-1.2,.85,2.1,1.2,.865,LINEN); tube([M@V((-2+.25*i,.35*math.sin(i*.7)-.1,.875)) for i in range(17)],[.05+.012*(i%5) for i in range(17)],BLUE,5); [ball((x,y,.92),.05,m,(1,1,1.8),6,M) for x,y,m in((-1.4,.5,EMB),(-.4,-.6,CHINA),(.8,.5,CHINA),(1.6,-.5,CHINA),(.2,.3,GOLD))]; candelabra(M@Matrix.Translation((-1.8,.9,.865)),2); light(r.cx,r.cy,2.4,'warm',12,5); place('maptable',r.cx,r.cy)
M=at(r.x0+2,r.y1-2.2); ball((0,0,.95),.55,BLUE,n=14,M=M); tube([M@V((.62*math.cos(a),0,.95+.62*math.sin(a))) for a in [k*pi/8 for k in range(17)]],.025,GOLD,5); lathe(M,[(.35,0),(.05,.1),(.05,.4)],WOOD,8); block(M,-.55,-.55,.55,.55,1.5); [shelves(at(r.x1-.05,r.y0+2+i*2.6,0,-90),2.4,2.6) for i in(0,1)]; shelves(at(r.x1-.05,r.y1-1.8,0,-90),2.4,2.6)
r=fur('still')           # everything in it hangs in mid-air; those pieces are separate and turn slowly
[slab(r.frame('n'),u,u+.8,0,.02,.3,.32,PLASTER) for u in(2,)]; cabinet(at(r.x1-.02,r.y1-3,0,-90),2.4,.5,.9); light(r.cx,r.cy,2.6,'cyan',14,4,0); place('still',r.cx,r.cy)
r=fur('bridge'); rug(r.cx,r.cy,2.2,r.d-2); 
r=fur('clock')           # the works of the tower clock: three faces, glowing from behind
def gear(M,R0,n,t,m,hub=.25):
    P=[]; 
    for i in range(n*4): a=2*pi*i/(n*4); rr=R0*(1 if i%4 in(1,2) else .88); P.append((rr*math.cos(a),rr*math.sin(a)))
    k=len(P); I=[(.7*R0*math.cos(2*pi*i/k),.7*R0*math.sin(2*pi*i/k)) for i in range(k)]
    A=[M@V((x,y,z)) for z in(-t/2,t/2) for x,y in P]+[M@V((x,y,z)) for z in(-t/2,t/2) for x,y in I]
    mesh(m,A,[(k+i,k+(i+1)%k,3*k+(i+1)%k,3*k+i) for i in range(k)]+[((i+1)%k,i,2*k+i,2*k+(i+1)%k) for i in range(k)]+[(i,(i+1)%k,k+(i+1)%k,k+i) for i in range(k)]+[(2*k+(i+1)%k,2*k+i,3*k+i,3*k+(i+1)%k) for i in range(k)])
    for i in range(3): N=M@Matrix.Rotation(i*pi/3,4,'Z'); box(N,-.72*R0,-.07*R0,-t*.4,.72*R0,.07*R0,t*.4,m)
    lathe(M@Matrix.Translation((0,0,-t)),[(0,0),(hub,0),(hub,2*t),(0,2*t)],m,10)
for k in(4,8,12):
    fr=r.frame(str(k)); L=fr.L; o=fr(L/2,3.6,.05); E_=(fr(L/2+1,3.6,.05)-o).normalized(); Nn=(fr(L/2,3.6,1)-fr(L/2,3.6,0)).normalized(); M=Matrix((E_,V((0,0,1)),Nn)).transposed().to_4x4(); M.translation=o
    lathe(M,[(0,.02),(2.35,.02),(2.35,0)],'Estate Clock',28,False); lathe(M,[(2.3,0),(2.3,.14),(2.6,.14),(2.6,0)],IRON,28,False)
    for h_ in range(12): N=M@Matrix.Rotation(h_*pi/6,4,'Z'); box(N,1.9,-.06,.03,2.25,.06,.07,IRON)
    for a,l in((.9,1.3),(2.2,1.9)): box(M@Matrix.Rotation(a,4,'Z'),-.3,-.05,.08,l,.05,.12,IRON)
    p=fr(L/2,3.4,2.2); light(p.x,-p.y,p.z,'fire',13,5,0)
CC=at(r.cx,r.cy,0); tube([X(r.cx,r.cy,4.6),X(r.cx,r.cy,9)],.12,IRON,8); 
for x,y,z,R0,n,tilt in((-3.4,1.8,5.6,1.7,18,0),(-1.0,2.3,5.8,1.1,12,0),(2.8,2.2,5.4,2.0,22,0),(.6,-1.8,6.6,1.5,16,0),(3.8,-1.6,6.2,1.0,12,0)): gear(at(r.cx+x,r.cy+y,z)@Matrix.Rotation(pi/2,4,'X'),R0,n,.18,GOLD if n<17 else IRON); tube([X(r.cx+x,r.cy+y-1.2,z),X(r.cx+x,r.cy+y+1.2,z)],.07,IRON)
for x,y in((-4.4,0),(4.4,0)): box(at(r.cx+x,r.cy+y),-.14,-2.6,4.6,.14,2.6,4.85,WOOD); [box(at(r.cx+x,r.cy+y+q*2.5),-.16,-.16,0,.16,.16,4.7,WOOD) for q in(-1,1)]; [solid(r.cx+x-.2,r.cy+y+q*2.5-.2,r.cx+x+.2,r.cy+y+q*2.5+.2,4) for q in(-1,1)]
tube([X(r.cx+.5,r.cy+3.4,9),X(r.cx+.5,r.cy+3.4,3.2)],.03,IRON,5); lathe(at(r.cx+.5,r.cy+3.4,2.7),[(0,0),(.3,.05),(.34,.3),(.3,.55),(0,.6)],GOLD,12)
hx,hy=r.cx+6.4,r.cy-5.2; box(at(hx,hy),-.9,-.9,.0,.9,.9,.05,IRON); box(at(hx,hy),-.75,-.75,.05,.75,.75,.09,WOOD); [box(at(hx,hy),-.75,q*.45-.05,.09,.75,q*.45+.05,.13,IRON) for q in(-1,1)]; tube([at(hx,hy)@V((-.15,-.62,.09)),at(hx,hy)@V((-.15,-.62,.2)),at(hx,hy)@V((.15,-.62,.2)),at(hx,hy)@V((.15,-.62,.09))],.02,IRON,5); place('hatch',hx,hy,180); place('clock',r.cx,r.cy); [root(r.frame(str(k)),1.5,.1,1.5,7.5,.26,40+k) for k in(2,6,10,14)]
# ---- under the house
r=fur('stairfoot'); flight(r.x0+.3,r.x1-.3,r.y0+8.2,r.y0+.3,4.5,None,STONE,True); solid(r.x0,r.y0,r.x1,r.y0+8.0,4.6); place('stair_under',r.cx,r.y0+8.7,0); place('foot_under',r.cx,r.y0+10.4,180)
def torch(r,side,u):
    fr=r.frame(side); tube([fr(u,1.9,.03),fr(u,2.1,.22)],.03,IRON,5); lathe(Matrix.Translation(fr(u,2.05,.24)),[(.04,0),(.09,.2),(.1,.22),(.03,.1)],IRON,8); [tube([Matrix.Translation(fr(u,2.2,.24))@V((q*.03,0,0)),Matrix.Translation(fr(u,2.2,.24))@V((q*.02,.02*q,.38-.08*abs(q)))],[.06,.004],FLAME,5) for q in(-1,0,1)]; p=fr(u,2.6,.8); light(p.x,-p.y,p.z,'warm',13,6.5)
torch(r,'w',r.d-2.4)
r=fur('wine'); [torch(r,s,u) for s,u in(('w',5),('w',15),('s',9),('e',3.4),('e',17))]
for i in range(3):
    x=r.x0+4.2+i*4.6
    for k in range(3): barrel(at(x,r.y0+12.2+k*1.5,0,90),1.25,True)
    box(at(x,r.y0+13.7),-.75,-2.4,.0,.75,2.4,.1,WOOD)
for x in(r.x0+9.5,r.x0+13.5):
    M=at(x,r.y0+.42); box(M,-1.8,0,0,1.8,.4,2.4,PANEL); block(M,-1.8,0,1.8,.4,2.4); [lathe(M@Matrix.Translation((-1.6+i*.4,.02,.25+j*.36))@Matrix.Rotation(pi/2,4,'X')@Matrix.Translation((0,0,-.1)),[(0,0),(.05,0),(.05,.12),(0,.13)],GREEN if (i*j)%3 else BLACK,6) for i in range(9) for j in range(6) if R.random()<.7]
r=fur('tunnel'); torch(r,'n',3.7)
r=fur('work')            # surgeons, tables, and the roots of the court's tree coming through the roof
[torch(r,s,u) for s,u in(('n',5),('n',33),('s',4),('s',14),('s',30),('w',4),('e',20))]
for x in(9,17,25,33):
    for y in(7.4,18.4):
        M=at(r.x0+x,r.y0+y,0,90); table(M,2.2,.95,.9,IRON,.05); 
        if (x+y)%3>.7: tube([M@V((-.9,0,1.05)),M@V((-.4,0,1.12)),M@V((.2,0,1.1)),M@V((.95,0,1.0))],[.12,.2,.24,.1],LINEN,8); ball((-1.0,0,1.05),.14,LINEN,(1.1,.9,1),8,M)
for x,y in((3.2,4),(3.2,23.5),(36,5)):
    M=at(r.x0+x,r.y0+y); lathe(M,[(1.05,0),(1.05,.3),(.95,.32),(.95,2.3),(1.05,2.32),(1.05,2.6),(0,2.7)],IRON,14); lathe(M,[(.97,.35),(.97,2.28)],VAT,14); [box(M@Matrix.Rotation(k*pi/3,4,'Z'),.94,-.05,.3,1.04,.05,2.35,IRON) for k in range(6)]; tube([M@V((0,0,2.7)),M@V((0,0,r.h))],.12,IRON); block(M,-1,-1,1,1,2.7); light(r.x0+x,r.y0+y,3.2,'red',9,3.4,0)
q=random.Random(9)
for i in range(16):       # roots
    a=q.uniform(0,2*pi); x,y=r.cx+q.uniform(-1.6,1.6),r.cy+q.uniform(-1.6,1.6); P=[(x,y,r.h+.1)]; 
    for k in range(5): x+=math.cos(a)*q.uniform(.3,1.5); y+=math.sin(a)*q.uniform(.3,1.5); P.append((x,y,r.h-(k+1)*q.uniform(.35,.75))); a+=q.uniform(-.5,.5)
    tube([X(*p) for p in P],[.2,.16,.12,.08,.05,.012],PANEL,6)
place('work',r.cx,r.cy); table(at(r.x0+2,r.cy+1,0,90),2.4,.8,.9); [lathe(at(r.x0+2,r.cy+.2+i*.4,.9),[(.06,0),(.06,.2),(.02,.25)],(VAT,GREEN,CHINA)[i%3],8) for i in range(5)]
r=fur('neck'); torch(r,'s',10); place('word_out',50*S-2.6,18*S,270); place('word_door',50*S,18*S,270); place('word_in',50*S+2.6,18*S,90)
r=fur('water')           # sixty boards over still water. Only some have a reflection: those hold.
W0=r.x0+2.6; box(at(0,0),r.x0-T,-(r.y1+T),-2.2,r.x1+T,-(r.y0-T),-1.9,STONE)
box(at(0,0),r.x0,-r.y1,-1.9,W0,-r.y0,0,FLAGS); ex=73*S; EY=r.y1-2.0; box(at(0,0),ex-3,-r.y1,-1.9,ex+3,-EY,0,FLAGS)
box(at(0,0),r.x0-T,-(18*S+1.5),-.3,r.x0,-(18*S-1.5),0,FLAGS); box(at(0,0),ex-1.5,-(r.y1+T),-.3,ex+1.5,-r.y1,0,FLAGS)
for i in range(7): box(at(0,0),W0+i*.38,-(r.y0+3),-1.9,W0+(i+1)*.38,-r.y0,-.26*(i+1),STONE)     # the way back out if you fall in
BD=1.9; NX,NY=int((r.x1-W0)//BD),int((EY-r.y0-3.2)//BD); BX,BY_=W0,EY-NY*BD; q=random.Random(41); c=(0,int((18*S-BY_)//BD)); path=[c]; goal=int((ex-BX)//BD)
while not (c[1]==NY-1 and abs(c[0]-goal)<=0):
    o=[(c[0]+a,c[1]+b) for a,b in((1,0),(0,1),(0,-1),(-1,0)) if 0<=c[0]+a<NX and 0<=c[1]+b<NY and (c[0]+a,c[1]+b) not in path and sum((c[0]+a+e,c[1]+b+f) in path for e,f in((1,0),(-1,0),(0,1),(0,-1)))==1 and not (c[1]+b==NY-1 and abs(c[0]+a-goal)>0 and abs((c[0]+a+.5)*BD+BX-ex)<4)]
    if not o or len(path)>22: c=(0,int((18*S-BY_)//BD)); path=[c]; continue
    c=q.choice(o); path.append(c)
BOARDS_=[(BX+(i+.5)*BD,BY_+(j+.5)*BD,(i,j) in path) for i in range(NX) for j in range(NY)]
[torch(r,s,u) for s,u in(('w',3.5),('w',19),('s',4),('s',25),('n',8),('n',20),('e',11))]; place('water',r.cx,r.cy)
for x,y in((r.x0+9,r.y0+1.2),(r.x0+19,r.y0+1.2)): lathe(at(x,y,-1.9),[(.8,0),(.8,1.8),(.5,2.1),(.48,8.6),(.8,9.2),(.8,9.4)],STONE,12)
r=fur('way'); torch(r,'w',8); 
r=fur('ezra')            # hers: pillars in a ring, water in the hollows, a grey cushion in the middle
for k in range(8):
    a=2*pi*(k+.5)/8; x,y=r.cx+12.2*math.sin(a),r.cy-12.2*math.cos(a); lathe(at(x,y),[(1.0,0),(1.0,.4),(.7,.7),(.66,7.6),(1.1,8.6),(1.2,9)],STONE,12); solid(x-.75,y-.75,x+.75,y+.75,9); tube([at(x,y)@V((.72*math.cos(t*.7),.72*math.sin(t*.7),t*.75)) for t in range(11)],[.13-.009*t for t in range(11)],IRON,5)
    x,y=r.cx+17.6*math.sin(a),r.cy-17.6*math.cos(a); lathe(at(x,y),[(.5,0),(.12,.15),(.1,1.1),(.42,1.3),(.45,1.45),(.2,1.35)],IRON,10); [tube([at(x,y,1.35)@V((.1*q_,0,0)),at(x,y,1.35)@V((.06*q_,.04,.6-.12*abs(q_)))],[.14,.005],FLAME,5) for q_ in(-1,0,1)]; solid(x-.4,y-.4,x+.4,y+.4,1.5); light(x,y,2.6,'red' if k%2 else 'fire',15,6)
lathe(at(r.cx,r.cy),[(0,.03),(3.2,.03),(3.4,0)],IRON,24,False); lathe(at(r.cx,r.cy,.03),[(0,0),(.55,.02),(.6,.12),(.45,.2),(0,.16)],CLOTH,14); place('ezra',r.cx,r.cy,0); place('foot_ezra',73*S,41.45*S+2,180)
for k in range(8): a=2*pi*k/8+.2; place('grave',r.cx+8.2*math.sin(a),r.cy-8.2*math.cos(a)); M=at(r.cx+8.2*math.sin(a),r.cy-8.2*math.cos(a),0,k*40); [box(M@Matrix.Translation((q_*.7,.2*q_,.0))@Matrix.Rotation(.12*q_,4,'Y'),-.45,-.5,.0,.45,.5,.09,STONE) for q_ in(-1,1)]
r=fur('welltunnel'); torch(r,'n',18); torch(r,'s',6)
r=fur('shaft'); [tube([X(r.cx-.35,r.y0+.25,z),X(r.cx+.35,r.y0+.25,z)],.025,IRON,5) for z in [.3+.35*k for k in range(22)]]; [tube([X(r.cx+q_*.35,r.y0+.25,0),X(r.cx+q_*.35,r.y0+.25,8)],.03,IRON,5) for q_ in(-1,1)]; light(r.cx,r.cy-2,6.5,'moon',14,5,0); place('well_up',r.cx,r.y0+1.0,0)
# ================================================================ pieces that stand by themselves (their own origin)
def alone(n):
    piece(n); return Matrix()
M=alone('Toy_Ball'); ball((0,0,.22),.22,RED,n=14); lathe(M,[(.222,.17),(.226,.22),(.222,.27)],GOLD,14)
M=alone('Toy_Horse')
for s in(-.17,.17): tube([V((s,-.62+1.24*i/12,.03+.2*((i-6)/6)**2)) for i in range(13)],.022,RED); [tube([V((s*.55,y*.6,.62)),V((s,y,.1))],[.05,.026],PAINT) for y in(-.4,.4)]
ball((0,0,.68),.17,PAINT,(.85,2.0,.9),12); tube([(0,.24,.74),(0,.38,.95),(0,.43,1.1)],[.13,.1,.085],PAINT,10); tube([(0,.38,1.13),(0,.52,1.06),(0,.64,.98)],[.085,.07,.05],PAINT,10); [tube([(s*.04,.38,1.18),(s*.05,.38,1.27)],[.025,.004],PAINT) for s in(-1,1)]; [ball((0,.3-.1*t/3,1.18-.12*t),.06,BLACK,(.5,1,1),6) for t in range(5)]; tube([(0,-.33,.74),(0,-.46,.7),(0,-.5,.45)],[.03,.045,.006],BLACK); lathe(Matrix.Translation((0,0,.68))@Matrix.Rotation(pi/2,4,'X'),[(.155,-.12),(.17,0),(.155,.12)],RED,14); [ball((s*.068,.45,1.12),.014,BLACK,n=6) for s in(-1,1)]
M=alone('Toy_Doll')      # a small chair with the rag doll in it
for s in(-.17,.17): box(M,s-.02,-.17,0,s+.02,-.13,.7,WOOD); box(M,s-.02,.13,0,s+.02,.17,.32,WOOD)
box(M,-.2,-.18,.3,.2,.18,.34,WOOD); box(M,-.17,-.17,.45,.17,-.14,.66,WOOD); ball((0,-.04,.46),.09,GREEN,(1,.8,1.35),8); ball((0,-.02,.65),.075,LINEN,n=10); [tube([(s*.05,0,.38),(s*.07,.17,.37),(s*.08,.2,.22)],.025,LINEN) for s in(-1,1)]; [tube([(s*.08,-.02,.52),(s*.15,.05,.44),(s*.12,.12,.4)],.02,LINEN) for s in(-1,1)]; ball((0,-.05,.69),.075,RED,(1.05,.95,.9),8); [ball((s*.028,.05,.66),.012,BLACK,n=6) for s in(-1,1)]
M=alone('Hearth_Back')   # the fireplace's back: swings in on the stair
box(M,-1.3,-.06,0,1.3,.06,1.5,IRON); [box(M,-1.1+k*.55,.06,.2,-1.02+k*.55,.09,1.3,IRON) for k in range(5)]; ball((0,.1,.8),.16,EMB,(1,.4,1),10)
M=alone('Word_Door')     # no handle, no keyhole
box(M,-1.5,-.12,0,1.5,.12,3.1,IRON); [ball((x,s*.13,z),.05,GOLD,n=6) for x in(-1.35,1.35) for z in(.3,1.2,2.1,2.9) for s in(-1,1)]
for s in(-1,1): tube([(-.9,s*.13,.3),(-.5,s*.14,1.2),(.1,s*.14,1.5),(.3,s*.14,2.2),(.9,s*.13,2.8)],[.05,.07,.06,.05,.02],IRON); tube([(-.8,s*.2,.5),(-.45,s*.21,1.2),(.1,s*.2,1.5)],.012,EMB,4)
M=alone('Board'); [box(M,-.72,y,-.08,.72,y+.42,0,BOARDS) for y in(-.68,-.21,.26)]; [box(M,x,-.7,-.16,x+.12,.7,-.08,WOOD) for x in(-.5,.38)]     # gaps between them: that is where the reflections show
M=alone('Card'); sheet('House Wax',[(-.16,-.05,0),(.16,-.05,0),(.16,0,.14),(-.16,0,.14),(.16,.05,0),(-.16,.05,0)],[(0,1,2,3),(3,2,4,5)],False)
M=alone('Hang_Chair'); chair(Matrix.Translation((0,0,-.6)))
M=alone('Hang_Cup'); lathe(M,[(0,-.06),(.03,-.06),(.055,.02),(.05,.02),(0,-.04)],CHINA,10); lathe(M,[(.02,-.12),(.09,-.1),(.02,-.11)],CHINA,10); tube([(.02,0,.0),(.12,0,.07),(.2,0,.05),(.3,0,-.02)],[.02,.03,.018,.004],MEAT)
M=alone('Hang_Book'); [box(Matrix.Rotation(a,4,'Y'),0,-.15,-.01,.22,.15,.012,RED if k in(0,6) else 'House Wax') for k,a in enumerate((-.1,-.35,-.7,-1.2,-1.9,-2.5,-3.0))]
M=alone('Hang_Lamp'); lathe(M,[(.09,-.25),(.02,-.2),(.03,-.02),(.08,0)],GOLD,10); lathe(M,[(.07,0),(.09,.1),(.05,.24),(.045,.24)],CHINA,10); ball((0,0,.08),.03,FLAME,(1,1,2),6)
M=alone('Hang_Vase'); lathe(M,[(0,-.2),(.07,-.2),(.13,-.05),(.05,.12),(.07,.18),(.05,.17)],BLUE,12); [tube([(0,0,.15),(.1*math.cos(a),.1*math.sin(a),.35),(.2*math.cos(a),.2*math.sin(a),.42)],.007,GREEN,4) for a in(0,2,4)]; [ball((.2*math.cos(a),.2*math.sin(a),.43),.045,CLOTH,n=6) for a in(0,2,4)]
M=alone('Hang_Table'); [box(Matrix.Translation((0,0,-.7)),-.6,-.4,.68,.6,.4,.74,WOOD)]; [box(Matrix.Translation((0,0,-.7)),x-.04,y-.04,0,x+.04,y+.04,.68,WOOD) for x in(-.5,.5) for y in(-.3,.3)]
# ================================================================ out
def build():
    artkit.clear_scene(); obs=[]
    for n,(A,B,M,Q_) in PIECES.items():
        if not B: continue
        me=bpy.data.meshes.new('House_'+n); me.from_pydata(A,[],B); names=list(dict.fromkeys(M)); [me.materials.append(artkit.material(m)) for m in names]; idx={m:i for i,m in enumerate(names)}
        me.polygons.foreach_set('material_index',[idx[m] for m in M]); me.polygons.foreach_set('use_smooth',Q_); me.validate(); o=bpy.data.objects.new('House_'+n,me); bpy.context.scene.collection.objects.link(o); obs.append(o)
    return obs
if __name__=='__main__':
    obs=build(); t={o.name[6:]:artkit.tris([o]) for o in obs}; print(sorted(t.items(),key=lambda q:-q[1])[:14],'total',sum(t.values())); f_=artkit.export(obs,'House.fbx'); print(f_,os.path.getsize(f_)//1024,'KB'); print(len(SOLID),'solids',len(LIGHT),'lights',len(PICT),'pictures',len(BOARDS_),'boards, holding',len(path)); import house_layout; print(house_layout.write(sys.modules[__name__]))
    from collections import Counter; print(Counter(l[0] for l in LIGHT))
    import house_layout; house_layout.write(sys.modules[__name__])
