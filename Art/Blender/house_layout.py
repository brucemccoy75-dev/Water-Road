# Writes HouseLayout.Data.cs from the plan in house.py, so the game and the models always agree.
import os
HEAD='''// Written by Art/Blender/house.py: do not edit by hand.
// Plan metres inside the Reborn house: x to the right and y down the page, z up from the floor's own level.
namespace WaterRoad.World
{
    public static partial class HouseLayout
    {
'''
def write(h):
    n=lambda v:('%.2f'%v).rstrip('0').rstrip('.').replace('-0','0') if abs(v)<.005 else ('%.2f'%v).rstrip('0').rstrip('.')
    f=lambda *v:', '.join(n(q)+'f' for q in v); b=lambda v:'true' if v else 'false'; q=lambda s:'"%s"'%s
    def rows(kind,name,R,doc): return '        /// <summary>%s</summary>\n        public static readonly %s[] %s =\n        {\n%s        };\n\n'%(doc,kind,name,''.join('            new %s(%s),\n'%(kind,r) for r in R))
    s=HEAD
    s+=rows('Room','Rooms',['%d, %s, %s, %s, %s'%(r.floor,q(r.id),q(r.name),f(r.x0,r.y0,r.x1,r.y1,r.h),b(r.round)) for r in h.RM.values()],'Floor, id, name, x0, y0, x1, y1, height, round.')
    s+=rows('Door','Doors',['%d, %s, %s, %s, %s'%(d[0],f(d[1]*h.S,d[2]*h.S),b(d[3]=='h'),f(d[4]),q(d[5])) for d in h.DOORS],'Floor, middle, whether its wall runs along x, width, kind.')
    s+=rows('Block','Blocks',['%d, %s, %s'%(o[0],f(*o[1:7]),b(o[7])) for o in h.SOLID],'What you bump into: floor, x0, y0, x1, y1, foot, height, whether you can see past it.')
    s+=rows('Lamp','Lamps',['%d, %s, %s, %s, %s'%(o[0],f(*o[1:4]),q(o[4]),f(*o[5:7]),b(o[7])) for o in h.LIGHT],'Floor, x, y, z, colour, range, intensity, flicker.')
    s+=rows('Place','Places',['%d, %s, %s'%(o[0],q(o[1]),f(*o[2:6])) for o in h.PLACE],'Floor, name, x, y, z, facing (degrees on the plan: 0 up the page, 90 right).')
    s+=rows('Picture','Pictures',['%d, %s, %s'%(o[0],f(*o[1:8]),q(o[8])) for o in h.PICT],'Floor, x, y, z, the way it faces, width, height, whose face.')
    s+=rows('Board','Boards',['%s, %s'%(f(o[0],o[1]),b(o[2])) for o in h.BOARDS_],'The boards over the still water: x, y, whether it holds.')
    s+='        public const float BoardSize = %sf;\n    }\n}\n'%n(h.BD)
    p=os.path.normpath(os.path.join(h.HERE,'..','..','Assets','WaterRoad','Scripts','Runtime','World','HouseLayout.Data.cs'))
    open(p,'w').write(s); return p
