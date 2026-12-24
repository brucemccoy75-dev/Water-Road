import numpy as np
from scipy.signal import butter,sosfilt,fftconvolve
from scipy.io import wavfile
R=48000;D=26.0;N=int(R*D);rng=np.random.default_rng(4);t=np.arange(N)/R
L=np.zeros(N);Rr=np.zeros(N)
def bp(x,a,b,o=2):return sosfilt(butter(o,[a,b],'bandpass',fs=R,output='sos'),x)
def lp(x,a,o=2):return sosfilt(butter(o,a,'low',fs=R,output='sos'),x)
def hp(x,a,o=2):return sosfilt(butter(o,a,'high',fs=R,output='sos'),x)
nz=lambda n:rng.standard_normal(n)
env=lambda *p:np.interp(t,[a for a,_ in p],[b for _,b in p])
def add(x,at=0,g=1,pan=0):
    i=int(at*R);n=min(len(x),N-i)
    if n<=0:return
    L[i:i+n]+=x[:n]*g*min(1,1-pan);Rr[i:i+n]+=x[:n]*g*min(1,1+pan)
def T(d):return np.arange(int(d*R))/R
mo,hit,wide,blk=14.9,15.55,18.3,23.4
def norm(x):return x/np.max(np.abs(x))
# road + engine
f=58+1.5*np.sin(t*.7)+.8*np.sin(t*2.3);ph=2*np.pi*np.cumsum(f)/R;eng=sum(np.sin(ph*k+k)*a for k,a in((.5,.35),(1,.8),(1.5,.25),(2,.5),(3,.22),(4,.14),(6,.06)));eng*=1+.12*lp(nz(N),30)*8
road=lp(nz(N),380)*2.2+bp(nz(N),500,1600)*.35
duck=env((0,0),(.8,1),(8.8,1),(10.5,.62),(13,.42),(14.2,.16),(14.88,.07),(14.93,1.5),(hit,1.8),(hit+.02,0))
add(eng*.030*duck);add(road*.040*duck);L+=lp(nz(N),300)*.03*duck
# radio: a slow old waltz in a small speaker
rad=np.zeros(N);sc={'A':220,'C':261.6,'D':293.7,'E':329.6,'F':349.2,'G':392,'a':440,'c':523.3,'d':587.3,'e':659.3}
beat=.56;mel='E a c . e d c . a G E . F a d . c a G . E D C . D E A . . .'.split();bass=['A','C','E','F','D','G','C','D','A','A']
for i,m in enumerate(mel):
    at=.2+i*beat
    if m!='.' :
        x=T(1.5);fr=sc[m];y=np.exp(-x*2.6)*(np.sin(2*np.pi*fr*x+.12*np.sin(2*np.pi*5.2*x))+.4*np.sin(4*np.pi*fr*x)*np.exp(-x*3));j=int(at*R);n=min(len(y),N-j);rad[j:j+n]+=y[:n]
    if i%4==0:
        x=T(1.4);fr=sc[bass[(i//4)%10]]/2;y=np.exp(-x*2)*np.tanh(2*np.sin(2*np.pi*fr*x));j=int(at*R);n=min(len(y),N-j);rad[j:j+n]+=.6*y[:n]
rad=np.tanh(bp(rad,350,2800)*2)+bp(nz(N),1500,4000)*.05
gate=env((0,0),(.8,1),(8.79,1),(8.8,.15),(9.3,.7),(10.54,.7),(10.55,.1),(10.9,.5),(11.74,.45),(11.75,.0),(12.1,.2),(12.9,.0),(26,0))
add(rad*.050*gate,0,1,.25);stat=bp(nz(N),900,6000)*env((8.75,0),(8.8,1),(9.4,.1),(10.5,.1),(10.55,.8),(10.9,.1),(11.7,.1),(11.75,1),(12.3,.15),(12.9,0));add(stat*.035,0,1,.25)
# the invention
trem=1+.35*np.sin(2*np.pi*11*t)*env((8.8,.2),(9,1),(13,1),(13.2,0))
hum=(np.sin(2*np.pi*110*t)+.6*np.sin(2*np.pi*220*t+1)+.35*np.sin(2*np.pi*331*t)+.2*np.sin(2*np.pi*1320*t))*trem
add(hum*.016*env((0,.15),(3,.3),(8.8,.5),(9.3,1),(13,1.1),(13.2,1),(14.2,.7),(14.75,.25),(14.9,0),(26,0)),0,1,.2)
whine=np.sin(2*np.pi*np.cumsum(np.interp(t,[8.8,10.5,11.7,13.1,14,26],[2600,3100,3600,4300,5200,5200]))/R)*env((8.8,0),(9.2,.4),(13,.8),(13.3,.5),(14.6,0),(26,0));add(whine*.006,0,1,.2)
for fr,g,d in((440,.6,0),(554.4,.4,.12),(659.3,.45,.24),(880,.35,.36)):
    x=T(1.75);add(np.sin(2*np.pi*fr*x)*np.minimum(1,x/.35)*np.clip((1.62-x)/.7,0,1)**1.3,13.1+d*.9,.018*g,.15)
def zap(at,d,g):
    n=int(d*R);x=T(d);c=np.zeros(n);k=rng.random(int(75*d/.3))**1.7*d
    for q in k:
        i=int(q*R);m=min(n-i,int(.004*R));c[i:i+m]+=nz(m)*np.exp(-np.arange(m)/(.0009*R))*(1-q/d)*rng.uniform(.3,1)
    buzz=np.sign(np.sin(2*np.pi*120*x))*bp(nz(n),1500,9000)*np.exp(-x*9)*1.4
    add(hp(c*2.2+buzz,700),at,g,.2);y=np.exp(-T(.03)*250)*nz(int(.03*R));add(y,at,g*1.2,.2)
zap(8.8,.75,.17);zap(10.55,.4,.09);zap(11.75,.55,.12);zap(13.02,.15,.05)
for a in np.arange(.7,13,.61):
    if 3.8<a<6.4:continue
    y=T(.02);add(np.sin(2*np.pi*3100*y)*np.exp(-y*400)+.4*nz(len(y))*np.exp(-y*600),a+rng.random()*.2,.011,.25)
# breath in the calm
b=T(.9);add(bp(nz(len(b)),600,2400)*np.sin(np.pi*b/.9)**2,13.75,.012)
# ---- the moose
def moose(d,f0,sd):
    r=np.random.default_rng(sd);x=T(d);fr=f0*np.interp(x,[0,.10,.35,.8,d],[.72,1.25,1.12,.95,.62])*(1+.035*np.sin(2*np.pi*23*x)+.03*lp(r.standard_normal(len(x)),40)*8);p=2*np.pi*np.cumsum(fr)/R
    s=(p/(2*np.pi)%1)*2-1;s=s*.7+.5*((p*.5/(2*np.pi)%1)*2-1)+.35*bp(r.standard_normal(len(x)),200,3000)*3
    o=sum(bp(s,c*.8,c*1.22)*g for c,g in((330,1.3),(640,1.2),(1150,.9),(2300,.55),(3400,.3)))+lp(s,220)*.6
    return norm(np.tanh(o*3.4))*np.interp(x,[0,.012,.5,d-.25,d],[0,1,.95,.6,0])
m=moose(1.15,128,3);m2=moose(1.1,171,9);cut=lambda y,at:y[:max(0,int((hit+.05-at)*R))]
add(cut(m,mo),mo,.62,-.15);add(cut(m2,mo),mo+.004,.33,.2)
x=T(.8);st=sum(np.sin(2*np.pi*fr*x*(1+.012*np.sin(2*np.pi*7*x+fr))) for fr in(1480,1568,1661,2093,2217,2960))/6;st=np.tanh(st*2.5)*np.minimum(1,x/.004)*np.exp(-x*1.6);add(cut(st,mo),mo,.24)
sub=np.sin(2*np.pi*(55*x-14*x**2))*np.exp(-x*2.5);add(cut(sub,mo),mo,.5)
x=T(.45);sk=np.tanh(3*bp(np.sin(2*np.pi*np.cumsum(1150+260*np.sin(2*np.pi*31*x)+90*nz(len(x)))/R)+.5*nz(len(x)),800,3600))*np.minimum(1,x/.05);add(sk,15.12,.30,.1)
# ---- the barrier
x=T(2.8);n=len(x)
cr=np.tanh(nz(n)*np.exp(-x*9)*2.2)+lp(nz(n),900)*np.exp(-x*5)*3;boom=np.sin(2*np.pi*(62*x-10*np.minimum(x,1)**2))*np.exp(-x*3.6)*1.5
met=sum(np.sin(2*np.pi*fr*x+rng.random()*6)*np.exp(-x*dc) for fr,dc in zip(rng.uniform(210,3900,30),rng.uniform(4,16,30)))*.16
gl=np.zeros(n)
for _ in range(120):
    a=int((.02+rng.random()**2*1.1)*R);k=int(.09*R);y=T(.09);gl[a:a+k]+=np.sin(2*np.pi*rng.uniform(3500,10500)*y)*np.exp(-y*rng.uniform(40,120))*rng.uniform(.05,.3)
for d2 in(.07,.16):
    a=int(d2*R);cr[a:]+=(nz(n-a)*np.exp(-x[:n-a]*14)*.9)
cs=cr+boom+met
# then the world goes far away
k=np.clip((x-.28)/.25,0,1);far=lp(cs,260)*1.1;add(np.tanh((cs*(1-k)+far*k)*1.5)*.88,hit,1.0);add(gl*(1-k*.75),hit,.35,.2);add(gl[::1]*(1-k*.8),hit+.03,.3,-.3)
x=T(wide-hit-.25);ring=np.sin(2*np.pi*4100*x)*np.minimum(1,x/.3)*.014;add(ring,hit+.25)
wn=lp(nz(len(x)),240)*.35*np.linspace(.1,1,len(x));add(wn,hit+.25,.35)
for a in(16.35,16.62,17.3,17.57):
    y=T(.22);add(np.sin(2*np.pi*(58*y-60*y*y))*np.exp(-y*16)*np.minimum(1,y/.006),a,.26)
x=T(1.9);add((np.sin(2*np.pi*110*x)+.6*np.sin(2*np.pi*331*x))*(1+.5*np.sin(2*np.pi*9*x))*np.linspace(1,0,len(x)),16.2,.016,.4)
# ---- outside: air, a racing engine, stones
x=T(blk-wide);fd=np.interp(x,[0,3.0,4.6,5.1],[1,1,.12,0]);wind=(bp(nz(len(x)),180,900)*1.4+bp(nz(len(x)),900,2600)*.3)*(1+.35*np.sin(2*np.pi*.37*x));L[int(wide*R):int(wide*R)+len(x)]+=wind*.11*fd;Rr[int(wide*R):int(wide*R)+len(x)]+=(bp(nz(len(x)),180,900)*1.4)*(1+.3*np.sin(2*np.pi*.31*x+1))*.11*fd
fr=np.interp(x,[0,.5,1.4,5.1],[118,150,128,70]);p=2*np.pi*np.cumsum(fr)/R;rev=np.tanh(sum(np.sin(p*k+k)/k**.7 for k in(1,2,3,4,6)));add(bp(rev,120,1500)*np.interp(x,[0,.05,2.5,4.4,5.1],[0,1,.55,.08,0]),wide,.085,.15)
for _ in range(34):
    a=wide+.1+rng.random()**1.3*3.4;y=T(.05);add(bp(nz(len(y)),500,3000)*np.exp(-y*90),a,rng.uniform(.03,.1)*np.interp(a,[18,22.5],[1,.15]),rng.uniform(-.5,.5))
# far below, after the picture has gone
y=T(1.8);add(lp(nz(len(y)),170)*np.exp(-y*3.2)*5+np.sin(2*np.pi*43*y)*np.exp(-y*4)*.6,23.62,.20);add(bp(nz(len(y)),400,1600)*np.exp(-y*2.4)*np.minimum(1,y/.12),23.7,.05)
# room
o=np.stack([L,Rr],1);ir=nz(int(.9*R))*np.exp(-np.arange(int(.9*R))/R*7);w=np.zeros_like(o);sel=env((14.88,0),(14.9,1),(15.8,1),(16,.2),(18.3,.5),(26,.5))
for c in(0,1):w[:,c]=lp(fftconvolve(o[:,c]*sel,ir)[:N],3500)*.028
o+=w;o=np.tanh(o*1.05);o*=.94/np.abs(o).max();o[-int(.12*R):]*=np.linspace(1,0,int(.12*R))[:,None]
# the game's cut: the mirror glance is a glimpse, 2.24 s (one bar of the waltz) shorter than in the mock-up, and the
# track ends when the terminal takes over
c0,cut=4.05,2.24;f=int(.08*R);i0,i1=int(c0*R),int((c0+cut)*R);k=np.linspace(0,1,f)[:,None]
j=o[i0:i0+f]*np.cos(k*np.pi/2)+o[i1:i1+f]*np.sin(k*np.pi/2)
o=np.concatenate([o[:i0],j,o[i1+f:]])[:int(22.4*R)];o[-int(.15*R):]*=np.linspace(1,0,int(.15*R))[:,None]
import sys;wavfile.write(sys.argv[1],R,(o*.92*32767).astype(np.int16))
db=lambda a,b:20*np.log10(np.sqrt(np.mean(o[int(a*R):int(b*R)]**2))+1e-9)
for a,b,n in((1,3.8,'road'),(3.9,4.4,'cut'),(6.56,6.9,'spark'),(12.2,12.6,'calm'),(12.66,12.9,'MOOSE'),(13.31,13.6,'HIT'),(14,16,'float'),(16.2,19,'outside'),(21.4,22.1,'far')):print(n,round(db(a,b),1),'dB peak',round(np.abs(o[int(a*R):int(b*R)]).max(),2))
