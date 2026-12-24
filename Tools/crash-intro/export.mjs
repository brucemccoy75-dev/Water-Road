// Writes the crash intro's set (Assets/WaterRoad/Resources/Intro/CrashSet.bytes) from scene.js, the mock-up's own
// scene, so the game shows exactly the approved road, car and invention. See README.md here.
//   node export.mjs <folder with node_modules and a/nature.glb> <output .bytes>
import {createRequire} from 'module';import http from 'http';import fs from 'fs';import path from 'path';import zlib from 'zlib';import {fileURLToPath} from 'url';
const [,,W,out]=process.argv,here=path.dirname(fileURLToPath(import.meta.url));const {chromium}=createRequire(path.resolve(W)+'/x.js')('playwright-core');
const tail=`
export async function dump(){
 const mats=[],mkey=new Map(),texs=[],tkey=new Map(),nodes=[];
 const tex=async(t,alpha)=>{if(!t)return -1;if(tkey.has(t.source.uuid+alpha))return tkey.get(t.source.uuid+alpha);const im=t.image,c=document.createElement('canvas');c.width=im.width;c.height=im.height;c.getContext('2d').drawImage(im,0,0);tkey.set(t.source.uuid+alpha,texs.length);texs.push({repeat:t.wrapS==THREE.RepeatWrapping?1:0,data:c.toDataURL(alpha?'image/png':'image/jpeg',.82).split(',')[1]});return texs.length-1};
 const NAMED=new Map([[strM,'refl'],[chM,'refl'],[reflR,'reflR'],[wm,'warn'],[tubeM,'tube'],[led,'led'],[led2,'led2'],[mirM.material,'mirror'],[glass.material,'crack'],[coneM,'cone'],[arcM,'arc']]);
 const mat=async m=>{const n=NAMED.get(m)||'';const unlit=m.isMeshBasicMaterial||m.isShaderMaterial?1:0,c=m.color||new THREE.Color(1,1,1),cut=m.alphaTest||0,blend=m.isShaderMaterial&&m!==coneM?0:m.transparent?(m.blending==2?2:1):0;
  const ti=n=='mirror'?-1:await tex(m.map,cut>0||blend>0);const river=m.isShaderMaterial&&m!==coneM;const e=m.emissive&&m.emissiveIntensity&&m.emissive.getHex()?[m.emissive.r*m.emissiveIntensity,m.emissive.g*m.emissiveIntensity,m.emissive.b*m.emissiveIntensity]:[0,0,0];
  const o={name:river?'river':n,c:[c.r,c.g,c.b,m.opacity??1],rough:m.roughness??1,metal:m.metalness??0,unlit,e,tex:ti,blend,cut,side:m.side==2?1:0,fog:m.fog===false||m.isShaderMaterial?0:1,vc:m.vertexColors?1:0,flat:m.flatShading?1:0};
  const k=JSON.stringify(o);if(!mkey.has(k)){mkey.set(k,mats.length);mats.push(o)}return[mkey.get(k),o]};
 const names=new Map([[car,'car'],[inn,'inn'],[ext,'ext'],[bon,'bonnet'],[wh,'wheel'],[mirG,'mirror'],[car.tag,'tag'],[dev,'dev'],[tubeG,'tube'],[needle,'needle'],[drv,'driver'],[glass,'crack'],[rail,'rail'],[scene.userData.far,'far']]);
 pieces.forEach((p,i)=>names.set(p.o,'piece'+i));cones.forEach((c,i)=>names.set(c,'cone'+i));arcs.forEach((a,i)=>names.set(a.m,'arc'+i));
 names.set(dust[0].o,'dust');const skip=new Set([sky,...TREES,...Object.values(people).map(p=>p.g),...shards.map(s=>s.o),...dust.slice(1).map(d=>d.o),...SP.flatMap(s=>s.L)]);
 car.add(drv);scene.updateMatrixWorld(true);
 const b64=a=>{const u=new Uint8Array(a.buffer);let s='';for(let i=0;i<u.length;i+=32768)s+=String.fromCharCode(...u.subarray(i,i+32768));return btoa(s)};
 const geom=async(list,inv)=>{const by=new Map();for(const[o,g0,m0]of list){const[mi,mo]=await mat(m0);let g=g0;const hasN=!!g.attributes.normal;if(mo.flat||!hasN){g=(g.index?g.toNonIndexed():g.clone());g.computeVertexNormals()}
   const M=inv.clone().multiply(o.matrixWorld),N=new THREE.Matrix3().getNormalMatrix(M),fl=M.determinant()<0;let e=by.get(mi);if(!e)by.set(mi,e={mi,p:[],n:[],u:[],c:[],i:[]});const base=e.p.length/3,p=g.attributes.position,n=g.attributes.normal,u=g.attributes.uv,c=g.attributes.color,t=m0.map,v=new THREE.Vector3();
   for(let i=0;i<p.count;i++){v.fromBufferAttribute(p,i).applyMatrix4(M);e.p.push(v.x,v.y,-v.z);v.fromBufferAttribute(n,i).applyMatrix3(N).normalize();e.n.push(v.x,v.y,-v.z);let a=u?u.getX(i):0,b=u?u.getY(i):0;if(t){a=a*t.repeat.x;b=b*t.repeat.y;if(t.flipY===false)b=1-b}e.u.push(a,b);if(mo.vc)e.c.push(c.getX(i),c.getY(i),c.getZ(i))}
   const ix=g.index?Array.from(g.index.array):Array.from({length:p.count},(_,i)=>i);for(let i=0;i<ix.length;i+=3)fl?e.i.push(base+ix[i],base+ix[i+1],base+ix[i+2]):e.i.push(base+ix[i],base+ix[i+2],base+ix[i+1])}
  return[...by.values()].map(e=>({mi:e.mi,nv:e.p.length/3,ni:e.i.length,p:b64(new Float32Array(e.p)),n:b64(new Int8Array(e.n.map(x=>Math.round(x*127)))),u:b64(new Float32Array(e.u)),c:e.c.length?b64(new Float32Array(e.c)):'',i:b64(new Uint32Array(e.i))}))};
 const walk=async(root,name,par)=>{const me=nodes.length;nodes.push({name,par});const list=[],kids=[];const go=o=>{if(skip.has(o)||o.isLight)return;if(o!==root&&names.has(o)){kids.push(o);return}if(o.isMesh)list.push([o,o.geometry,o.material]);o.children.forEach(go)};go(root);
  const parO=par<0?null:nodes[par].o;nodes[me].o=root;const L=parO?parO.matrixWorld.clone().invert().multiply(root.matrixWorld):new THREE.Matrix4();const P=new THREE.Vector3(),q=new Q(),S=new THREE.Vector3();L.decompose(P,q,S);nodes[me].t=[P.x,P.y,-P.z,-q.x,-q.y,q.z,q.w];nodes[me].parts=await geom(list,root.matrixWorld.clone().invert());for(const k of kids)await walk(k,names.get(k),me)};
 await walk(scene,'world',-1);
 for(const n of['Pine_1','Pine_2','Pine_4']){nodes.push({name:n,par:-2,t:[0,0,0,0,0,0,1],parts:await geom(PINES[n].map(m=>[m.o,m.o.geometry,m.m]),new THREE.Matrix4())})}
  // the driver's own view of their arms: hands and plain sleeves of the full-detail body, at rest, facing the way the car goes
 const ARM=/^(upperarm|lowerarm|hand|index|middle|ring|pinky|thumb)_/,arms=[];
 for(const[sex,n]of[['F','nova'],['M','male']]){const P=people[n];P.g.updateMatrixWorld(true);const I=car.matrixWorld.clone().invert();const J=Object.keys(P.b).filter(k=>ARM.test(k)),jx=new Map(J.map((k,i)=>[P.b[k],i]));const at=k=>{const v=wp(P.b[k]).applyMatrix4(I);return[v.x,v.y,-v.z]};
  const out={sex,joints:J.map(k=>[k,...at(k)]),parts:[]};
  for(const part of['skin','cloth']){const p=[],nn=[],u=[],bi=[],bw=[],ix=[];for(const m of P.ms.filter(m=>m.material.name.startsWith(part))){const g=m.geometry.index?m.geometry:m.geometry,A=g.attributes,base=p.length/3,score=[],v=V(),q=V();const nm=new THREE.Matrix3();
    for(let i=0;i<A.position.count;i++){m.getVertexPosition(i,v).applyMatrix4(m.matrixWorld).applyMatrix4(I);p.push(v.x,v.y,-v.z);const M=new THREE.Matrix4().multiplyScalar(0);let s=0;const w=[];
     for(let k=0;k<4;k++){const b=m.skeleton.bones[A.skinIndex.getComponent(i,k)],x=A.skinWeight.getComponent(i,k);if(x<=0)continue;const E=new THREE.Matrix4().multiplyMatrices(b.matrixWorld,m.skeleton.boneInverses[A.skinIndex.getComponent(i,k)]);for(let e=0;e<16;e++)M.elements[e]+=E.elements[e]*x;if(jx.has(b)){s+=x;w.push([jx.get(b),x])}}
     v.fromBufferAttribute(A.normal,i).applyMatrix3(nm.setFromMatrix4(I.clone().multiply(M).multiply(m.bindMatrix))).normalize();nn.push(v.x,v.y,-v.z);u.push(A.uv?A.uv.getX(i):0,A.uv?1-A.uv.getY(i):0);score.push(s);for(let k=0;k<4;k++){bi.push(w[k]?.[0]??0);bw.push(w[k]?w[k][1]/s:0)}}
    const f=g.index.array;for(let i=0;i<f.length;i+=3)if(score[f[i]]>.35&&score[f[i+1]]>.35&&score[f[i+2]]>.35)ix.push(base+f[i],base+f[i+2],base+f[i+1])}
   const used=[...new Set(ix)],re=new Map(used.map((o,i)=>[o,i])),pick=(a,k)=>used.flatMap(o=>a.slice(o*k,o*k+k));
   out.parts.push({nv:used.length,ni:ix.length,p:b64(new Float32Array(pick(p,3))),n:b64(new Int8Array(pick(nn,3).map(x=>Math.round(x*127)))),u:b64(new Float32Array(pick(u,2))),bi:b64(new Uint8Array(pick(bi,4))),bw:b64(new Float32Array(pick(bw,4))),i:b64(new Uint32Array(ix.map(o=>re.get(o))))})}
  arms.push(out)}
 nodes.forEach(n=>delete n.o);return{mats,texs,nodes,trees:TREELIST,arms}}
`;
const src=fs.readFileSync(here+'/scene.js','utf8').replaceAll(/box\(\.14,\.85,\.14\)/g,'new THREE.BoxGeometry(.14,.85,.14)').replace("for(const o of K[n]){const m=o.material.clone();","for(const p of pts){const s=(p[3]||1)*hh/(hi-lo);(globalThis.TREELIST??=[]).push([n,p[0],p[1]-.15,-p[2],s,-p[4]])}for(const o of K[n]){const m=o.material.clone();")
 .replace("m.roughness=1;const im=","m.roughness=1;((globalThis.PINES??={})[n]??=[]).find(x=>x.o==o)||PINES[n].push({o,m});const im=").replace("await person('dark'","0&&await person('dark'")+tail;
const html=`<script type=importmap>{"imports":{"three":"/node_modules/three/build/three.module.js","three/addons/":"/node_modules/three/examples/jsm/"}}</script><canvas id=c></canvas><script type=module>import * as S from '/scene.js';window.S=S;window.ready=1</script>`;
const sv=http.createServer((q,r)=>{const u=decodeURI(q.url.split('?')[0]);const send=(t,d)=>{r.writeHead(d?200:404,{'content-type':t});r.end(d||'')};if(u=='/')return send('text/html',html);if(u=='/scene.js')return send('text/javascript',src);fs.readFile(path.join(W,u),(e,d)=>send(u.endsWith('js')?'text/javascript':'application/octet-stream',d))}).listen(0);
const b=await chromium.launch({executablePath:process.env.CHROME||'/opt/pw-browsers/chromium',args:['--no-sandbox']}).catch(()=>chromium.launch({executablePath:'/usr/bin/google-chrome',args:['--no-sandbox']}));
const p=await b.newPage();p.on('pageerror',e=>console.log('ERR',e.message,e.stack?.slice(0,300)));await p.goto(`http://localhost:${sv.address().port}/`);await p.waitForFunction('window.ready',{timeout:40000});
const j=await p.evaluate(()=>S.dump());await b.close();sv.close();
const B=[];const i32=v=>{const x=Buffer.alloc(4);x.writeInt32LE(v);B.push(x)},f32=(...v)=>{for(const a of v){const x=Buffer.alloc(4);x.writeFloatLE(a);B.push(x)}},str=s=>{const x=Buffer.from(s);i32(x.length);B.push(x)},raw=s=>{const x=Buffer.from(s,'base64');i32(x.length);B.push(x)};
i32(0x31435257);i32(j.texs.length);for(const t of j.texs){i32(t.repeat);raw(t.data)}
i32(j.mats.length);for(const m of j.mats){str(m.name);f32(...m.c,m.rough,m.metal,...m.e,m.cut);i32(m.unlit);i32(m.tex);i32(m.blend);i32(m.side);i32(m.fog);i32(m.vc)}
let tri=0;i32(j.nodes.length);for(const n of j.nodes){str(n.name);i32(n.par);f32(...n.t);i32(n.parts.length);let k=0;for(const g of n.parts){i32(g.mi);i32(g.nv);raw(g.p);raw(g.n);raw(g.u);raw(g.c);raw(g.i);tri+=g.ni/3;k+=g.ni/3}console.log(n.name,n.par,n.parts.length,'parts',k,'tris')}
i32(j.trees.length);for(const t of j.trees){str(t[0]);f32(...t.slice(1))}
i32(j.arms.length);for(const a of j.arms){str(a.sex);i32(a.joints.length);for(const q of a.joints){str(q[0]);f32(...q.slice(1))}for(const g of a.parts){i32(g.nv);for(const k of['p','n','u','bi','bw','i'])raw(g[k])}console.log('arms',a.sex,a.joints.length,'joints',a.parts.map(g=>g.ni/3+' tris').join(' + '),a.joints.filter(q=>/hand_|01_r/.test(q[0])).map(q=>q[0]+' '+q.slice(1).map(x=>x.toFixed(2))).join(' | '))}
const z=zlib.gzipSync(Buffer.concat(B),{level:9});fs.writeFileSync(out,z);console.log('mats',j.mats.length,'texs',j.texs.map(t=>Math.round(t.data.length*.75/1024)+'k').join(),'trees',j.trees.length,'tris',tri,'bytes',z.length);j.mats.forEach((m,i)=>console.log(i,JSON.stringify(m)));
