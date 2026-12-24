// The 3D scenes. boot.js says when to play which part of the timeline. Pictures are pieces of the real program; see pieces.py.
import {Scene,PerspectiveCamera,WebGLRenderer,ShaderMaterial,BufferGeometry,BufferAttribute,InstancedBufferGeometry,InstancedBufferAttribute,Mesh,Group,Texture,CanvasTexture,Color,Vector3,LinearFilter,LinearMipmapLinearFilter,LinearSRGBColorSpace,ColorManagement,DoubleSide,CustomBlending,OneFactor,OneMinusSrcAlphaFactor} from 'three';
import gsap from 'gsap';
import {few,sea} from './folder.js';
import {K} from './times.json';
ColorManagement.enabled=false;
const D=window.DATA,{map,pos}=D,rtl=D.l==='ar',dir=rtl?-1:1,q=new URLSearchParams(location.search),root=document.documentElement;
const $=s=>document.querySelector(s),$$=s=>[...document.querySelectorAll(s)];
const clamp=(x,a,b)=>Math.max(a,Math.min(b,x));
export function start({slow,failed,still,less}){
const renderer=new WebGLRenderer({canvas:$('#c'),alpha:false,antialias:true,stencil:false,powerPreference:'high-performance'});let started,over=false;const begun=new Promise(r=>{started=r});
const giveUp=()=>{if(over)return;over=true;renderer.setAnimationLoop(null);const t=tl?tl.time():0;slow(t);setTimeout(()=>{renderer.dispose();renderer.forceContextLoss()},900)};
const weak=q.has('weak')||(navigator.deviceMemory||8)<=3||(navigator.hardwareConcurrency||8)<=4;
renderer.outputColorSpace=LinearSRGBColorSpace;renderer.setClearColor(0,0);
const phone=matchMedia('(pointer:coarse)').matches&&Math.min(window.screen.width,window.screen.height)<600;
const scene=new Scene,cam=new PerspectiveCamera(30,1,1,400);
const st={dirty:true,idle:!weak&&!less,scale:1,min:phone?.5:.6,base:1,time:0};
// the light of the room: two colours that every surface shares
const TA={value:new Color('#5cc4f5')},TB={value:new Color('#6f7fe8')};
const own={blending:CustomBlending,blendSrc:OneFactor,blendDst:OneMinusSrcAlphaFactor};

/* ---------- pictures ---------- */
const tex={};let waiting=4;
for(const k of ['A','B','C','D']){const i=new Image;i.onerror=failed;i.onload=()=>{let src=i;if((navigator.deviceMemory||8)<=2){src=document.createElement('canvas');src.width=src.height=1024;src.getContext('2d').drawImage(i,0,0,1024,1024)}
 const t=tex[k];t.image=src;t.needsUpdate=true;if(!--waiting)try{ready()}catch(e){console.error(e);failed()}};
 const t=tex[k]=new Texture;t.flipY=false;t.premultiplyAlpha=k==='D';t.minFilter=LinearMipmapLinearFilter;t.magFilter=LinearFilter;t.anisotropy=weak?2:Math.min(8,renderer.capabilities.getMaxAnisotropy());i.src=D[k]}
const mesh=(g,m,p)=>{const o=new Mesh(g,m);o.frustumCulled=false;if(p)p.add(o);return o};
const geo=(o,ix)=>{const g=new BufferGeometry;for(const k in o)g.setAttribute(k,new BufferAttribute(new Float32Array(o[k][0]),o[k][1]));if(ix)g.setIndex(ix);return g};
const rim=(w,h,r,n=8)=>{const o=[];for(let c=0;c<4;c++){const x=(c===0||c===3?1:-1)*(w/2-r),y=(c<2?1:-1)*(h/2-r);for(let i=0;i<n;i++){const t=(c+i/(n-1))*Math.PI/2;o.push([x,y,Math.cos(t),Math.sin(t)])}}return o};

/* ---------- a thin glassy plate with a picture on it ---------- */
const plateMat=k=>new ShaderMaterial({premultipliedAlpha:true,uniforms:{t:{value:tex[k]},o:{value:1},l:{value:1},ta:TA,tb:TB},
 vertexShader:'attribute float a;varying vec2 v;varying float s;varying vec3 e,m;void main(){v=uv;s=a;vec4 p=modelViewMatrix*vec4(position,1.);m=normalize(mat3(modelViewMatrix)*vec3(0.,0.,1.));e=p.xyz;gl_Position=projectionMatrix*p;}',
 fragmentShader:'uniform sampler2D t;uniform float o,l;uniform vec3 ta,tb;varying vec2 v;varying float s;varying vec3 e,m;void main(){vec3 c;if(s<.5){c=texture2D(t,v).rgb*l;vec3 r=reflect(normalize(e),m);float g=r.x*.9+r.y*1.1,h=smoothstep(.05,.35,g)*smoothstep(.75,.4,g);c+=h*.05*l;}else{float k=s-1.;c=mix(tb*.35,ta*1.15+.12,k*k);c*=.35+.65*l;}gl_FragColor=vec4(c,1.)*o;}'});
function plateGeo(u,w,h,r,d){const p=[],uv=[],a=[],ix=[],R=rim(w,h,r),N=R.length;const put=(x,y,z,e)=>{p.push(x,y,z);uv.push((u[0]+(x/w+.5)*u[2])/2048,(u[1]+(.5-y/h)*u[3])/2048);a.push(e);return a.length-1};
 const P=R.map(([x,y,c,s])=>[x+c*r,y+s*r]),c=put(0,0,0,0),f=P.map(([x,y])=>put(x,y,0,0));for(let i=0;i<N;i++)ix.push(c,f[i],f[(i+1)%N]);
 const A=P.map(([x,y])=>put(x,y,0,1+Math.max(0,Math.min(1,.5+.5*y/h+.5*x/w)))),B=P.map(([x,y])=>put(x,y,-d,1));for(let i=0;i<N;i++){const j=(i+1)%N;ix.push(A[i],B[i],A[j],A[j],B[i],B[j])}
 return geo({position:[p,3],uv:[uv,2],a:[a,1]},ix)}
const P={},stage=new Group,desk=new Group;scene.add(stage);
function piece(n,key,w,r,d,parent,crop){const u=crop||map[key].u,h=w*u[3]/u[2],o=mesh(plateGeo(u,w,h,r,d),plateMat(map[key].a),parent);o.matrixAutoUpdate=false;return P[n]={m:o,w,h,s:{x:0,y:0,z:0,rx:0,ry:0,rz:0,k:1,o:0,l:1}}}
const U=.01,home={};for(const n of ['base','list','opts','stage','color','sym','ways','apply']){const[x,y,w,h]=pos[n];piece(n,n,w*U,(n==='apply'?20:n==='base'?10:11)*U,n==='base'?.12:.13,desk);home[n]={x:(x+w/2-500)*U,y:(393-y-h/2)*U}}
piece('conv','converter',11.6,.12,.2,stage);piece('hist','history',11.6,.12,.2,stage);
for(let i=0;i<4;i++){piece('w_'+i,'look'+i,12.2,.12,.2,stage)}
for(let i=0;i<5;i++)piece('f'+i,'photo'+i,4.4,.16,.12,stage);
const sizes=[256,128,64,32,16];{const u=map.photo2.u;sizes.forEach((_,i)=>piece('z'+i,'photo2',[4.6,3.0,1.9,1.2,.75][i],.10,.12,stage,[u[0]+50,u[1],u[3],u[3]]))}
const names=Object.keys(P);

/* ---------- the laptop ---------- */
const metal=new ShaderMaterial({side:DoubleSide,uniforms:{ta:TA,tb:TB,glow:{value:0}},
 vertexShader:'varying vec3 n,p;void main(){vec4 q=modelViewMatrix*vec4(position,1.);p=q.xyz;n=normalize(mat3(modelViewMatrix)*normal);gl_Position=projectionMatrix*q;}',
 fragmentShader:'uniform vec3 ta,tb;varying vec3 n,p;void main(){vec3 N=normalize(n),V=normalize(p);if(dot(N,V)>0.)N=-N;vec3 r=reflect(V,N);float top=smoothstep(.15,.95,r.y),strip=smoothstep(.5,.62,r.x*.55+r.y*.75)*smoothstep(.98,.8,r.x*.55+r.y*.75),f=pow(1.-max(0.,dot(N,-V)),3.);vec3 c=vec3(.04,.048,.06)+(vec3(.075,.088,.105)*top+vec3(.15,.17,.19)*strip)*(.35+.65*smoothstep(-9.,9.,p.x*.8+p.y));c+=ta*smoothstep(.35,1.,-r.x)*.38+tb*smoothstep(.35,1.,r.x)*.38+mix(ta,tb,.5+.5*N.x)*f*.3;gl_FragColor=vec4(c,1.);}'});
function slab(w,h,t,r,b){const p=[],nn=[],ix=[],K=5,R=rim(w,h,r,10),N=R.length;for(let k=0;k<K*2;k++){const top=k>=K,a=((top?k-K:k)/(K-1))*Math.PI/2+(top?0:-Math.PI/2),e=b*(1-Math.cos(a)),z=(top?t/2-b:-t/2+b)+Math.sin(a)*b;for(const[x,y,c,s]of R){p.push(x+c*(r-e),y+s*(r-e),z);nn.push(c*Math.cos(a),s*Math.cos(a),Math.sin(a))}}
 for(let k=0;k<K*2-1;k++)for(let i=0;i<N;i++){const j=(i+1)%N,A=k*N+i,B=k*N+j;ix.push(A,B,A+N,B,B+N,A+N)}
 for(const z of [-1,1]){const c=p.length/3;p.push(0,0,z*t/2);nn.push(0,0,z);const o=z<0?0:(K*2-1)*N;for(let i=0;i<N;i++)ix.push(c,o+i,o+(i+1)%N)}return geo({position:[p,3],normal:[nn,3]},ix)}
const lap=new Group,lid=new Group;scene.add(lap);
const body=mesh(slab(16.2,11,.46,.75,.12),metal,lap);body.rotation.x=-Math.PI/2;body.position.y=.23;
{ // keyboard, its light and the touch pad: one mesh
 const p=[],k=[],ix=[];const quad=(a,b,c,d,v)=>{const i=k.length;p.push(...a,...b,...c,...d);k.push(...v);ix.push(i,i+1,i+2,i,i+2,i+3)};
 const Y=.466;quad([-7.35,Y,-4.55],[7.35,Y,-4.55],[7.35,Y,.95],[-7.35,Y,.95],[2,2,2,2]);
 quad([-2.6,Y,1.5],[2.6,Y,1.5],[2.6,Y,4.9],[-2.6,Y,4.9],[3,3,3.4,3.4]);
 const key=(x,z,w,d)=>{const t=Y+.09,i=.07,a=x-w/2,b=x+w/2,c=z-d/2,e=z+d/2;const T=[[a+i,t,c+i],[b-i,t,c+i],[b-i,t,e-i],[a+i,t,e-i]],B=[[a,Y+.01,c],[b,Y+.01,c],[b,Y+.01,e],[a,Y+.01,e]];quad(...T,[0,0,.06,.06]);for(let n=0;n<4;n++){const m=(n+1)%4;quad(T[n],T[m],B[m],B[n],[.35,.35,1,1])}};
 for(let r=0;r<5;r++){const n=[14,14,13,12,14][r],w=14.4/n;for(let c=0;c<n;c++)key(-7.2+w*(c+.5),-4.1+r*.92,w-.13,.79)}
 [[-6.6,1.2],[-5.25,1.2],[-3.9,1.2],[0,6.2],[3.9,1.2],[5.25,1.2],[6.6,1.2]].forEach(([x,w])=>key(x,.5,w-.0,.79));
 var deck=mesh(geo({position:[p,3],k:[k,1]},ix),new ShaderMaterial({side:DoubleSide,uniforms:{ta:TA,glow:{value:0}},vertexShader:'attribute float k;varying float v;void main(){v=k;gl_Position=projectionMatrix*modelViewMatrix*vec4(position,1.);}',fragmentShader:'uniform vec3 ta;uniform float glow;varying float v;void main(){vec3 c=v>2.5?vec3(.085,.1,.118)+(v-3.)*.05:v>1.5?vec3(.012,.016,.02)+ta*.2*glow:mix(vec3(.05,.058,.068),ta*.42*glow+.02,v);gl_FragColor=vec4(c,1.);}'}),lap)}
lid.position.set(0,.5,-5.45);lap.add(lid);
{const s=mesh(slab(16.2,10.6,.24,.7,.09),metal,lid);s.position.set(0,5.3,0)}
const flatMat=(u,f)=>new ShaderMaterial({premultipliedAlpha:true,uniforms:u,vertexShader:'varying vec2 v;void main(){v=uv;gl_Position=projectionMatrix*modelViewMatrix*vec4(position,1.);}',fragmentShader:f});
const rect=(w,h)=>geo({position:[[-w/2,-h/2,0,w/2,-h/2,0,w/2,h/2,0,-w/2,h/2,0],3],uv:[[0,0,1,0,1,1,0,1],2]},[0,1,2,0,2,3]);
const bez=mesh(plateGeo([0,0,1,1],15.9,10.3,.6,.01),flatMat({},'void main(){gl_FragColor=vec4(.012,.014,.018,1.);}'),lid);bez.position.set(0,5.3,.126);

const screenU={l:{value:0},ta:TA,tb:TB},screen=mesh(rect(15.3,9.56),flatMat(screenU,`uniform float l;varying vec2 v;float box(vec2 p,vec2 c,vec2 h,float r){vec2 q=abs(p-c)-h+r;return length(max(q,0.))+min(max(q.x,q.y),0.)-r;}
 void main(){vec2 p=vec2(v.x*1.6,v.y);vec3 c=mix(vec3(.03,.07,.15),vec3(.05,.26,.46),smoothstep(0.,1.2,v.y+v.x*.3));for(int i=0;i<5;i++){float f=float(i),y=.12+f*.15+.09*sin(p.x*2.3+f*1.2)+.04*sin(p.x*4.6-f);c=mix(c,mix(vec3(.05,.20,.42),vec3(.13,.55,.86),f*.24),smoothstep(.0,.32,y-v.y)*.30);}
 float a=fwidth(p.y);c=mix(c,vec3(.045,.06,.085),step(v.y,.062)*.86);for(int i=0;i<5;i++){float f=float(i),z=box(p,vec2(.8+(f-2.)*.052,.031),vec2(.015),.005);vec3 g=i==0?vec3(.36,.72,1.):i==1?vec3(1.,.78,.35):i==2?vec3(.95):i==3?vec3(.45,.85,.70):vec3(.70,.55,1.);c=mix(c,g,smoothstep(a,0.,z)*.9);}
 gl_FragColor=vec4(c*l,1.);}`),lid);screen.position.set(0,5.32,.14);
desk.position.set(0,5.6,.17);desk.scale.setScalar(1.03);lid.add(desk);
deck.renderOrder=-1;screen.renderOrder=1;bez.renderOrder=2;for(const o of [body,lid.children[0]])o.renderOrder=3; // front to back
const lg=map.logo.u,badge=mesh(plateGeo([lg[0]+8,lg[1]+8,lg[2]-16,lg[3]-16],3.1,3.1,1.55,.05),plateMat('C'),lid);badge.position.set(0,5.3,-.15);badge.rotation.y=Math.PI;
/* ---------- light: all added on top, no real blur anywhere ---------- */
const add=(g,u,v,f,p=scene)=>{const m=mesh(g,new ShaderMaterial({...own,transparent:true,depthWrite:false,side:DoubleSide,uniforms:{ta:TA,tb:TB,...u},vertexShader:v,fragmentShader:f}),p);m.visible=false;return m};
const haloU={o:{value:0},s:{value:20},p:{value:new Vector3}};
const halo=add(rect(2,2),haloU,'uniform vec3 p;uniform float s;varying vec2 v;void main(){v=position.xy;vec4 q=viewMatrix*vec4(p,1.);q.xy+=position.xy*s;gl_Position=projectionMatrix*q;gl_Position.z=gl_Position.w*.99999;}','uniform vec3 ta,tb;uniform float o;varying vec2 v;void main(){float d=max(0.,1.-length(v));gl_FragColor=vec4(mix(tb,ta,d)*d*d*o,0.);}');halo.renderOrder=-2;
// dust in the air
const dustU={t:{value:0},s:{value:1}};{const N=weak?40:120,p=[],c=[],ix=[];let s=99;const rnd=()=>(s=(s*16807)%2147483647)/2147483647;for(let n=0;n<N;n++){const x=(rnd()-.5)*70,y=rnd()*34-10,z=rnd()*50-32,r=.03+rnd()*.07;for(const[a,b]of[[-1,-1],[1,-1],[1,1],[-1,1]]){p.push(x,y,z);c.push(a*r,b*r)}const b=n*4;ix.push(b,b+1,b+2,b,b+2,b+3)}
 var dust=add(geo({position:[p,3],c:[c,2]},ix),dustU,'attribute vec2 c;uniform float t;varying vec2 v;varying float k;void main(){vec3 p=position;p.y=mod(p.y+10.+t*.25,34.)-10.;p.x+=sin(t*.2+position.z)*.6;vec4 q=viewMatrix*vec4(p,1.);v=sign(c);k=.35+.65*fract(position.x*7.3);q.xy+=c;gl_Position=projectionMatrix*q;}','uniform vec3 ta;varying vec2 v;varying float k;void main(){float d=max(0.,1.-length(v));gl_FragColor=vec4((ta*.6+.3)*d*k*.6,0.);}');dust.visible=true}
const logoU={o:{value:0}},logoGlow=add(rect(11,9.4),logoU,'varying vec2 v;void main(){v=uv*2.-1.;gl_Position=projectionMatrix*modelViewMatrix*vec4(position,1.);}','uniform vec3 ta;uniform float o;varying vec2 v;void main(){float d=max(0.,1.-length(v));gl_FragColor=vec4(ta*d*d*o,0.);}',lid);logoGlow.position.set(0,5.3,-.135);

/* ---------- the folders ---------- */
const sg=map.signs.u,sign=n=>{const i=D.signs.indexOf(n);if(i<0)throw Error('sign '+n);return[(sg[0]+i%12*160+1)/2048,(sg[1]+(i/12|0)*160+1)/2048,158/2048,158/2048]},rgb=c=>new Color(c).toArray(),photo=i=>map['photo'+i].u.map(v=>v/2048);
const CO={amber:'#FFC83D',orange:'#F9812A',red:'#E5484D',pink:'#E5569B',purple:'#9B5DE0',indigo:'#5B6CE0',blue:'#1787E0',cyan:'#22B8D6',teal:'#12A594',green:'#3FAE55',lime:'#9BC53D',brown:'#A47551'};
const look=(a,b,s,p)=>({a:rgb(CO[a]||a),b:rgb(CO[b||a]||b),s:p!==undefined?photo(p):s?sign(s):[0,0,0,0],md:p!==undefined?2:s?1:0}),plain=look('#FFD257','#F5B32E');
const FU={d:{value:tex.D},ph:{value:tex.B},ta:TA,tb:TB};
// the looks every folder goes through, one after the other; a whole number is one of them, and in between it turns over
const seq=[
 [look('blue','cyan','Star'),plain,look('teal','green','Image'),look('pink','purple','Star'),look('orange','red','Star'),look('teal','lime','Star'),look('blue','cyan','Star'),look('indigo','purple','Music'),look('orange','pink','🚀'),look('pink','purple','2026'),look('teal','cyan','🎧'),plain,look('teal','cyan',0,0),look('blue','indigo','Work'),look('pink','purple','2026')],
 [look('pink','purple','Heart'),plain,look('green','lime','Receipt'),look('teal','cyan',0,0)],
 [look('orange','red','Fire'),plain,look('pink','red','Music'),look('blue','cyan','Star')],
 [plain,plain,look('cyan','blue','Travel'),look('orange','red','Fire')],
 [plain,plain,look('indigo','purple','Code'),look('green','teal','Plant')],
 [plain,plain,plain,plain]];
const NF=seq.length,crowd=few(NF,FU),crowdM=mesh(crowd.g,crowd.m,scene),H=seq.map(()=>({x:0,y:0,z:0,rx:0,ry:0,rz:0,k:0,o:.10,up:0,l:1,m:0}));
const mixes=['Star','Heart','Music','Image','Travel','Code','Work','Games','Home','Camera','Book','Food','Cloud','Gift','Rocket','Coffee','Sport','Plant','Money','Trophy'].map((s,i)=>{const p=[['blue','cyan'],['pink','purple'],['orange','red'],['teal','green'],['indigo','purple'],['green','lime'],['cyan','indigo'],['red','pink']][i%8];return look(p[0],p[1],s)});
const ocean=sea(weak?15:25,weak?10:19,mixes,FU,dir),seaM=mesh(ocean.g,ocean.m,scene);seaM.visible=false;
const ca=new Color,cb=new Color;
function folders(t){let any=false;const A=crowd.a;H.forEach((h,i)=>{const q=seq[i],j=clamp(Math.floor(h.m),0,q.length-1),n=Math.min(j+1,q.length-1),f=clamp(h.m-j,0,1),e=f*f*(3-2*f),on=e>.5?q[n]:q[j],a=q[j],b=q[n],bob=Math.sin(t*.9+i*1.7);
  if(h.k>.002)any=true;ca.fromArray(a.a).lerp(cb.fromArray(b.a),e);A.iP.array.set([h.x,h.y+bob*.13,h.z,h.k*.42*(1+.12*Math.sin(e*Math.PI))],i*4);A.iR.array.set([h.rx,h.ry+e*Math.PI*2*dir+Math.sin(t*.6+i)*.05,h.rz+bob*.012,h.o+Math.sin(e*Math.PI)*.35],i*4);
  A.iA.array.set([ca.r,ca.g,ca.b,on.md+clamp(h.l,.02,1.9)/2],i*4);ca.fromArray(a.b).lerp(cb.fromArray(b.b),e);A.iB.array.set([ca.r,ca.g,ca.b,h.up],i*4);A.iS.array.set(on.s,i*4)});for(const k in A)A[k].needsUpdate=true;crowdM.visible=any}
// words on glass: the names of the folders and the sizes of an icon
const words=(text,h,wide_=6)=>{const cv=document.createElement('canvas'),c=cv.getContext('2d'),W=128*wide_;cv.width=W;cv.height=128;const tx=new CanvasTexture(cv),draw=()=>{c.clearRect(0,0,W,128);c.font='700 74px SP,Segoe UI,sans-serif';c.textAlign='center';c.textBaseline='middle';c.direction=rtl?'rtl':'ltr';c.fillStyle='#fff';c.fillText(text,W/2,66);tx.needsUpdate=true;st.dirty=true};draw();document.fonts.load('700 74px SP','Aا').then(draw,()=>{});
 const o=mesh(rect(h*wide_,h),new ShaderMaterial({...own,transparent:true,depthWrite:false,uniforms:{m:{value:tx},o:{value:0}},vertexShader:'varying vec2 v;void main(){v=uv;gl_Position=projectionMatrix*modelViewMatrix*vec4(position,1.);}',fragmentShader:'uniform sampler2D m;uniform float o;varying vec2 v;void main(){gl_FragColor=texture2D(m,v)*o;}'}),scene);o.renderOrder=6;o.visible=false;return o};
const tags=(rtl?['صور','فواتير','موسيقى','سفر','برمجة']:['Photos','Invoices','Music','Travel','Code']).map(n=>words(n,1.05)),marks=sizes.map(n=>words(String(n),.72,3)),drive=words(rtl?'الشغل (E:)':'Work (E:)',1.15,7);
// a ring of every colour, and the one that is on the folder now
const wheelU={o:{value:0},r:{value:0},p:{value:0},t:{value:0}},wheel=mesh(rect(2,2),new ShaderMaterial({...own,transparent:true,depthWrite:false,uniforms:wheelU,vertexShader:'varying vec2 v;void main(){v=position.xy;gl_Position=projectionMatrix*modelViewMatrix*vec4(position*7.4,1.);}',
 fragmentShader:`uniform float o,r,p,t;varying vec2 v;vec3 hue(float h){return clamp(abs(mod(h*6.+vec3(0.,4.,2.),6.)-3.)-1.,0.,1.);}void main(){float n=26.,a=atan(v.x,v.y)/6.2832,g=a*n,i=floor(g+.5),h=fract(i/n+1.);float near=min(abs(h-fract(p)),1.-abs(h-fract(p)));float big=smoothstep(.055,.0,near),w=clamp(r*1.7-h*.7,0.,1.);w=1.-pow(1.-w,3.);float R=.80;
 float an=i/n*6.2832;vec2 c=vec2(sin(an),cos(an))*R*(.6+.4*w);float s=(.060+.034*big)*w,d=length(v-c),f=fwidth(d);vec2 e=(v-c)/max(s,.001);vec3 k=mix(hue(h),hue(fract(h+.09)),.5+.4*(e.x-e.y)*.7);k=mix(k,vec3(1.),.10)*(.86+.16*e.y);float m=smoothstep(s,s-f*1.5,d),q=smoothstep(f*1.5,0.,abs(d-s-.018))*big;float glow=exp(-d*16.)*.22*w*(1.+2.*big);gl_FragColor=(vec4(k*m,m)+vec4(vec3(1.)*q,q)*(1.-m)+vec4(k*glow,0.)*(1.-m))*o;}`}),scene);wheel.renderOrder=-1;wheel.visible=false;
// a wall of symbols, bent around the folder
const wallU={d:{value:tex.D},s:{value:0},r:{value:0},o:{value:0},ta:TA,tb:TB};{const R=weak?4:7,N=weak?22:38,g=new InstancedBufferGeometry;g.setIndex([0,1,2,0,2,3]);g.setAttribute('position',new BufferAttribute(new Float32Array([-1,-1,0,1,-1,0,1,1,0,-1,1,0]),3));const A=[],B=[];for(let r=0;r<R;r++)for(let i=0;i<N;i++){A.push(i,r-(R-1)/2,(Math.sin(i*91.7+r*47.3)*4375.5)%1,r%2?-1:1);B.push(...sign(D.signs[(i*7+r*13)%D.signs.length]))}
 g.setAttribute('A',new InstancedBufferAttribute(new Float32Array(A),4));g.setAttribute('B',new InstancedBufferAttribute(new Float32Array(B),4));g.instanceCount=R*N;
 var wall=add(g,wallU,`attribute vec4 A,B;uniform float s,r;varying vec2 v,p;varying float k,h_;void main(){float N=${N}.,a=(fract((A.x+s*A.w*.9+A.y*.5)/N+.5)-.5)*6.2832*.62,R=24.;float h=abs(A.z),e=clamp(r*2.2-h*1.1,0.,1.);e=1.-pow(1.-e,3.);h_=h;p=position.xy;v=B.xy+vec2(p.x*.72+.5,.5-p.y*.72)*B.zw;vec3 q=vec3(p*1.08,0.);float w=(1.-e)*(3.+h*4.);q.yz=mat2(cos(w),sin(w),-sin(w),cos(w))*q.yz;q.y+=A.y*2.6;q.z-=(1.-e)*46.;q.y+=(1.-e)*(h-.5)*40.;float c=cos(a),d=sin(a);vec3 b=vec3(q.x*c+(R-q.z)*d,q.y,q.x*d-(R-q.z)*c+13.);b.y+=5.;k=e*smoothstep(1.95,1.2,abs(a));gl_Position=projectionMatrix*viewMatrix*vec4(b,1.);}`,
 'uniform sampler2D d;uniform vec3 ta,tb;uniform float o,s;varying vec2 v,p;varying float k,h_;void main(){vec2 q=abs(p)-1.+.28;float e=length(max(q,0.))+min(max(q.x,q.y),0.)-.28,f=fwidth(e),a=smoothstep(f*.5,-f*.5,e);vec2 i=step(abs(p),vec2(.69));vec4 g=texture2D(d,v)*i.x*i.y;float on=smoothstep(.86,1.,sin(h_*40.+s*2.2));vec3 c=mix(vec3(.10,.115,.16),mix(tb,ta,p.y*.5+.5)*.55,on*.8+.10);c+=mix(tb,ta,p.y*.5+.5)*smoothstep(-.07,-.02,e)*.30;c=c*(1.-g.a)+g.rgb*mix(.62,1.,on);a*=k*o;gl_FragColor=vec4(c*a,a);}')}
// the eight shapes on their ring
const ringG=new Group;scene.add(ringG);const forms=[...Array(8)].map((_,i)=>{const u=map['form'+i].u.map(v=>v/2048),m=mesh(rect(5.8,4.98),new ShaderMaterial({...own,transparent:true,depthWrite:false,side:DoubleSide,uniforms:{d:{value:tex.D},u:{value:u},o:{value:0},l:{value:1}},vertexShader:'uniform vec4 u;varying vec2 v;void main(){v=u.xy+vec2(uv.x*.86,1.-uv.y)*u.zw;gl_Position=projectionMatrix*modelViewMatrix*vec4(position,1.);}',fragmentShader:'uniform sampler2D d;uniform float o,l;varying vec2 v;void main(){vec4 c=texture2D(d,v);gl_FragColor=vec4(c.rgb*l,c.a)*o;}'}),ringG);m.visible=false;return m});
// a USB stick
const usb=new Group;scene.add(usb);usb.visible=false;{mesh(slab(5.2,10.4,1.5,1.1,.3),new ShaderMaterial({uniforms:{ta:TA,tb:TB},vertexShader:metal.vertexShader,fragmentShader:metal.fragmentShader.replace('vec3(.04,.048,.06)','vec3(.085,.105,.19)')}),usb);const c=mesh(slab(3.5,3.0,.95,.16,.06),new ShaderMaterial({uniforms:{ta:TA,tb:TB},vertexShader:metal.vertexShader,fragmentShader:metal.fragmentShader.replace('vec3(.04,.048,.06)','vec3(.30,.33,.37)')}),usb);c.position.y=6.5;for(const x of[-.75,.75]){const q=mesh(slab(.72,.72,.98,.08,.02),flatMat({},'void main(){gl_FragColor=vec4(.02,.025,.03,1.);}'),usb);q.position.set(x,6.9,0)}}

/* ---------- direction ---------- */
const C={x:0,y:0,z:0,tx:0,ty:0,tz:0,sx:0,sy:0,p:1},L={open:1,y:0,ry:0,on:1,rx:0},I={open:0,on:0},F0={halo:.5,hs:21,hy:5,look:0,logo:.25,rise:0,wave:0,tag:0,wh:0,wr:0,wp:.92,wall:0,ws:0,ring:0,rs:0,usb:0,ux:0,mk:0,fan:0,fs:0,flow:0},F={...F0},LEN=19.12;
// the light of the room in every scene
const tints=[['#5cc4f5','#6f7fe8'],['#5ccbea','#5f7df0'],['#ffc85c','#f2637e'],['#45dba4','#22a5cf'],['#ff8fc4','#9a7cf5'],['#c3a6ff','#6f7bf5'],['#62cdff','#5f7df0'],['#4fe0c8','#2f9be0'],['#8ea6ff','#5b6ce0'],['#f08fe0','#8a6cf0'],['#ff9f74','#d95f9c'],['#7cc4ff','#8a7cf5'],['#5cc4f5','#5f7df0']].map(t=>t.map(c=>new Color(c)));
let wide=true,tl,size=[1,1],far=1;
const spread=n=>{let h=7;for(const c of n)h=(h*31+c.charCodeAt(0))%997;return h/997};
const lift={base:.5,list:2.5,opts:3.4,stage:3.2,color:4.6,sym:5.8,ways:7.0,apply:8.2};
const inScreen=n=>({x:home[n].x,y:home[n].y,z:n==='base'?0:.05,rx:0,ry:0,rz:0,k:1,o:1});
const shots=()=>{const side=wide?.215*dir:0,up=wide?0:-.17,A={tz:0,p:1};return[
 {x:0,y:8.4,z:wide?37:38,tx:0,ty:5.0,sx:0,sy:wide?.155:.09},
 {x:-17*dir,y:12.5,z:23.5,tx:-.4*dir,ty:6.4,sx:side*1.14,sy:up},
 {x:7*dir,y:wide?14.5:17,z:27,tx:-1.5*dir,ty:-.5,tz:-3,sx:side*.7,sy:wide?.05:-.04,p:.7},
 {x:-5*dir,y:7.5,z:31,tx:0,ty:5,sx:side,sy:up},
 {x:6*dir,y:6,z:29,tx:0,ty:5,sx:-side,sy:up},
 {x:-5*dir,y:5.6,z:29,tx:0,ty:5,sx:side,sy:up},
 {x:0,y:8.5,z:32,tx:0,ty:4.8,sx:0,sy:wide?.10:.03},
 {x:-6*dir,y:6.5,z:29,tx:0,ty:5,sx:side,sy:up},
 {x:8*dir,y:7.5,z:30,tx:0,ty:5,sx:-side,sy:up},
 {x:-6*dir,y:6.5,z:29,tx:0,ty:5,sx:side,sy:up},
 {x:-10*dir,y:8,z:29,tx:.5*dir,ty:4.8,tz:-3,sx:side,sy:up},
 {x:0,y:5.4,z:31,tx:0,ty:5,sx:0,sy:wide?.10:.02},
 {x:0,y:15,z:wide?52:49,tx:0,ty:4.6,sx:0,sy:wide?-.215:-.255}].map(o=>({...A,...o}))};
const trio=[{x:-8.6,y:6.6,z:3.2,rz:.10,k:.94,ry:.34},{x:8.8,y:8.0,z:1.6,rz:-.09,k:.84,ry:-.36},{x:7.6,y:2.6,z:5.0,rz:-.05,k:.74,ry:-.30}],trioTall=[{x:-4.3,y:10.8,z:2.6,rz:.08,k:.66,ry:.25},{x:4.2,y:12.6,z:.8,rz:-.08,k:.60,ry:-.28},{x:4.6,y:2.2,z:6,rz:-.05,k:.56,ry:-.25}];
const hero=()=>wide?trio:trioTall;
function build(){const at=tl?.time()||0;tl?.kill();
 const S=shots();Object.assign(C,S[0]);Object.assign(L,{open:1,y:0,ry:0,on:1,rx:0});Object.assign(F,F0);
 for(const n of names)Object.assign(P[n].s,home[n]?inScreen(n):{x:0,y:-4,z:-10,rx:.8,ry:0,rz:0,k:.6,o:0,l:1});
 H.forEach((h,i)=>{Object.assign(h,{x:0,y:5,z:0,rx:0,ry:0,rz:0,k:0,o:.10,up:0,l:1,m:0});if(i<3){const q=hero()[i];Object.assign(h,q,{x:q.x*dir,ry:q.ry*dir,rz:q.rz*dir})}});
 tl=gsap.timeline({defaults:{ease:'power2.inOut',lazy:false},onUpdate(){st.dirty=true}});
 let X=0; // some scenes show several things one after the other: everything after them moves on by X
 const to=(o,v,t,d,e)=>tl.to(o,{...v,duration:d,...(e?{ease:e}:{})},t+X),set=(o,v,t)=>tl.set(o,v,t+X),cam_=(i,t,d)=>to(C,S[i],t,d),room=(v,t,d=.45)=>to(F,{look:v},t,d,'none');
 const one={x:0,y:5,z:1.5,rx:0,ry:-.16*dir,rz:0,k:wide?1.42:1.16,o:.10,up:0,l:1};
 // 0 -> 1 the window leaves the screen in layers, and the folders fly on
 cam_(1,.05,.82);room(1,.1);to(F,{hs:26,halo:.6},.1,.6);to(L,{ry:.10*dir},.05,.8);
 for(let i=0;i<3;i++)to(H[i],{x:H[i].x*1.9,y:H[i].y+4,z:16,k:0,ry:H[i].ry+1.6*dir},.03+i*.03,.42,'power2.in');
 for(const n in home){const s=P[n].s;to(s,{z:lift[n],x:home[n].x*1.07,y:home[n].y*1.08},.22+lift[n]*.03,.52,n==='base'?undefined:'back.out(1.3)')}
 // 1 -> 2 the layers fly past, the laptop goes, hundreds of folders rise; then one wave gives each a look
 cam_(2,1.04,.86);room(2,1.1);for(const n in home){const s=P[n].s,a=spread(n)*6.283;to(s,{z:22+spread(n)*12,x:home[n].x*1.6+Math.cos(a)*6,y:home[n].y*1.5+Math.sin(a)*5,rx:Math.sin(a)*.9,ry:Math.cos(a)*.9},1.02+spread(n)*.12,.44,'power2.in');to(s,{o:0},1.24+spread(n)*.10,.14,'none')}
 to(L,{y:-26,rx:.25},1.16,.46,'power2.in');to(F,{rise:1},1.22,.78,'none');to(F,{hs:34,halo:.5,hy:2},1.2,.6);
 to(F,{wave:1},1.98,.9,'none');X+=.9;
 // 2 -> 3 five of them come forward and are read by their names
 to(F,{rise:0},2.02,.44,'none');cam_(3,2.06,.8);room(3,2.1);to(F,{hs:24,halo:.6,hy:5},2.1,.5);
 const five=wide?[[-4.3,7.4,.4],[.4,8.0,-.6],[-3.0,3.3,2.0],[1.5,3.5,1.6],[4.9,6.2,-1.0]]:[[-2.7,9.2,0],[2.7,9.2,0],[-2.7,4.9,.4],[2.7,4.9,.4],[0,.7,.8]];
 for(let i=0;i<5;i++){const[x,y,z]=five[i];set(H[i],{x:x*dir*2,y:-7,z:z+7,rx:.7,ry:-.9*dir,rz:0,k:0,m:1,l:1,o:.10,up:0},2.2);to(H[i],{x:x*dir,y,z,rx:0,ry:.10*dir,k:wide?.80:.68},2.24+i*.05,.42,'power3.out');to(H[i],{m:2},2.60+i*.045,.19,'power1.inOut')}to(F,{tag:1},2.42,.2,'none');
 // 3 -> 4 one of them stays, inside a ring of every colour
 to(F,{tag:0},3.02,.12,'none');for(let i=1;i<5;i++)to(H[i],{x:H[i].x+(five[i][0]*3+4)*dir,y:five[i][1]*1.8-4,z:14,k:0,ry:2*dir},3.02+i*.02,.34,'power2.in');cam_(4,3.05,.8);room(4,3.1);to(H[0],{...one},3.12,.6,'power3.inOut');to(H[0],{m:3},3.34,.4,'power1.inOut');to(F,{wh:1},3.3,.2,'none');to(F,{wr:1},3.3,.66,'power1.out');
 to(F,{wp:1.05},4.02,.26);to(H[0],{m:4},4.04,.28,'power1.inOut');to(F,{wp:1.44},4.36,.26);to(H[0],{m:5},4.38,.28,'power1.inOut');to(F,{wp:1.56},4.70,.24);to(H[0],{m:6},4.72,.26,'power1.inOut');X+=1;
 // 4 -> 5 the ring opens into a wall of symbols; then letters and an emoji
 to(F,{wh:0},4.04,.24,'none');cam_(5,4.06,.8);room(5,4.1);to(F,{wall:1},4.10,.8,'none');to(F,{ws:1.4},4.05,.95,'power2.out');to(H[0],{ry:.16*dir,k:wide?1.34:1.12,z:2.4},4.1,.6);to(H[0],{m:7},4.42,.34,'power1.inOut');
 to(F,{ws:3.2},5.0,1.1,'power1.inOut');to(H[0],{m:8},5.02,.26,'power1.inOut');to(H[0],{m:9},5.42,.26,'power1.inOut');to(H[0],{m:10},5.82,.26,'power1.inOut');X+=1.1;
 // 5 -> 6 the eight shapes take their turn on a ring
 to(F,{wall:0},5.04,.46,'none');to(F,{ws:5},5.02,.6,'power2.in');to(H[0],{y:13,z:10,k:0,rx:-.8},5.04,.36,'power2.in');cam_(6,5.06,.76);room(6,5.1);to(F,{ring:1},5.26,.62,'power2.out');to(F,{hs:30,halo:.75},5.2,.4);
 to(F,{rs:4},5.98,1.2,'sine.inOut');X+=1.2;
 // 6 -> 7 a folder opens, its photos come out, and one of them becomes its cover
 to(F,{ring:2},6.02,.36,'power2.in');cam_(7,6.06,.76);room(7,6.1);to(F,{hs:24,halo:.6},6.1,.4);set(H[0],{...one,ry:.14*dir,y:-8,z:4,k:wide?1.3:1.1,m:11,rx:.4},6.1);to(H[0],{y:wide?3.9:3.7,z:1.4,rx:.04},6.16,.40,'power3.out');to(H[0],{o:.95,up:.7},6.40,.24,'power2.out');
 for(let i=0;i<5;i++){const j=i-2,s=P['f'+i].s;set(s,{x:0,y:3.6,z:1.1-i*.05,rx:-.1,ry:0,rz:0,k:.6,o:0,l:1},6.4);to(s,{o:1},6.46+i*.03,.05,'none');to(s,{x:j*(wide?3.0:1.9)*dir,y:(wide?9.0:9.0)-j*j*.36,z:.2-Math.abs(j)*.6,rz:-j*.10*dir,ry:-j*.10*dir,k:wide?.70:.60},6.46+i*.03,.36,'power3.out');}
 to(P.f0.s,{x:0,y:wide?3.4:3.3,z:3.6,rx:0,rz:0,ry:.14*dir,k:wide?.86:.76},6.80,.17,'power2.in');to(P.f0.s,{o:0},6.955,.02,'none');to(H[0],{o:.10,up:0,m:12},6.80,.18,'power2.in');
 // 7 -> 8 a stick for the pocket, with an icon and a name of its own
 for(let i=1;i<5;i++)to(P['f'+i].s,{y:18,z:8,rx:-.8,o:0},7.02+i*.015,.28,'power2.in');cam_(8,7.05,.78);room(8,7.1);set(F,{ux:1},7.1);to(F,{usb:1},7.14,.52,'power3.out');to(H[0],{x:(wide?1.7:1.2)*dir,y:wide?4.6:5.2,z:4.4,ry:-.20*dir,rx:0,k:wide?.80:.72},7.1,.6);to(H[0],{m:13},7.36,.40,'power1.inOut');to(F,{ux:0},7.7,.2,'none');
 // 8 -> 9 one picture, in every size Windows asks for
 to(F,{ux:1},8.02,.1,'none');to(F,{usb:2},8.02,.34,'power2.in');to(H[0],{y:14,z:12,k:0,rx:-.7},8.02,.32,'power2.in');cam_(9,8.06,.76);room(9,8.1);
 set(P.conv.s,{x:3*dir,y:5,z:-40,rx:0,ry:-.1*dir,k:1,l:.42},8.1);to(P.conv.s,{x:.6*dir,y:6.2,z:-5,ry:.08*dir,o:1},8.14,.5,'power3.out');
 const st_=wide?[[-4.6,5.1],[-.7,4.35],[1.9,3.85],[3.7,3.5],[4.9,3.3]]:[[-2.4,6.4],[2.2,5.6],[-3.0,2.6],[-.2,2.3],[2.0,2.1]];
 for(let i=0;i<5;i++){const s=P['z'+i].s;set(s,{x:-4.6*dir,y:5.1,z:3-i*.02,rx:0,ry:0,rz:0,k:.3,o:0},8.3);to(s,{o:1},8.42,.06,'none');to(s,{x:st_[i][0]*dir,y:st_[i][1],z:3,ry:.10*dir,k:wide?.9:.86},8.42+i*.05,.34,'back.out(1.2)')}to(F,{mk:1},8.78,.16,'none');
 // 9 -> 10 back through time, to the folder Windows made
 to(F,{mk:0},9.02,.1,'none');for(let i=0;i<5;i++)to(P['z'+i].s,{y:-8,z:12,rx:1,o:0},9.02+i*.02,.28,'power2.in');to(P.conv.s,{y:20,rx:-.6,o:0},9.02,.32,'power2.in');cam_(10,9.05,.8);room(10,9.1);
 set(P.hist.s,{x:0,y:5.4,z:-46,rx:0,ry:.12*dir,k:1.1,l:.40},9.1);to(P.hist.s,{y:6.8,z:-15,o:1},9.14,.5,'power3.out');
 const row=(i,b)=>{const j=i-b,f=Math.max(0,-j),d=Math.max(0,j);return f?{x:((wide?-4.6:-3.0)+f*(wide?1.9:1.35))*dir,y:(wide?8.6:8.9)+f*.12,z:-1-f*.5,ry:(.30-f*.08)*dir,k:wide?.42:.34,l:.95}:{x:(-1.6+d*2.5)*dir,y:4.0+d*.5,z:4.2-d*3.6,ry:.12*dir,k:(wide?1.0:.78)*(d>4.4?0:1),l:1-Math.min(.6,d*.18)}};
 for(let i=0;i<6;i++){set(H[i],{...row(i,0),z:-40,y:9,k:0,rx:0,rz:0,o:.10,up:0,m:i?3:14},9.1);to(H[i],row(i,0),9.20+i*.045,.46,'power3.out')}
 for(let n=1;n<6;n++)for(let i=0;i<6;i++)to(H[i],row(i,n),10.0+(n-1)*.155,.15,n<5?'power1.inOut':'power2.out');X+=.8;
 // 10 -> 11 dark, light, and in your language
 to(P.hist.s,{y:22,rx:-.6,o:0},10.02,.32,'power2.in');for(let i=0;i<6;i++)to(H[i],{y:14,z:12,k:0,rx:-.7},10.02+(5-i)*.015,.30,'power2.in');cam_(11,10.06,.7);room(11,10.1);to(F,{fan:1},10.26,.5,'power2.out');to(F,{hs:30,halo:.8},10.2,.3);
 for(let i=1;i<4;i++)to(F,{fs:i},11.1+(i-1)*.7,.5,'power2.inOut');X+=2.1;
 // 11 -> 12 the laptop again; it closes, and the folders gather around the mark on its lid
 for(const n in home)set(P[n].s,inScreen(n),11.0);set(L,{ry:.7*dir,rx:0,y:-24},11.1);to(F,{fan:0},11.12,.3,'power2.in');cam_(12,11.14,.72);room(12,11.2);to(L,{y:0,ry:Math.PI+.10*dir},11.2,.6,'power3.out');to(L,{on:0},11.5,.2,'none');to(F,{logo:1},11.6,.24,'power2.out');to(F,{hs:30,hy:7,halo:.8},11.4,.5);
 const last=wide?[[-12.5,6.6,1,.95],[12.6,7.2,0,.90],[-9.4,1.9,6,.72],[9.6,2.1,6,.74],[-17.4,4.4,-3,.8]]:[[-5.9,9.6,9,.56],[5.7,1.9,11,.56],[-5.6,1.6,5,0],[5.6,1.4,5,0],[0,14.8,-3,0]];
 last.forEach(([x,y,z,k],i)=>{set(H[i],{x:x*dir*.4,y:-6,z:z-8,rx:.6,ry:1.6*dir,rz:0,k:0,o:.10,up:0,l:1,m:[0,0,0,2,3][i]},11.3);to(H[i],{x:x*dir,y,z,rx:0,ry:-Math.sign(x)*.30*dir,rz:-Math.sign(x)*.07*dir,k},11.42+i*.04,.46,'back.out(1.1)')});
 tl.to({},{duration:.01},LEN-.01);
 st.dirty=true;tl.pause(at)}

function resize(){const w=innerWidth,h=$('#c').clientHeight||innerHeight;size=[w,h];cam.aspect=w/h;wide=w/h>1.05;far=wide?Math.max(1,1.55/cam.aspect):Math.min(2.6,.98/cam.aspect);st.base=Math.min(devicePixelRatio||1,weak?1.5:w<800?2:1.75);apply()}
function apply(){renderer.setPixelRatio(st.base*st.scale);renderer.setSize(size[0],size[1],false);st.dirty=true}
let lw=innerWidth,lh=innerHeight;addEventListener('resize',()=>{if(innerWidth===lw&&Math.abs(innerHeight-lh)<140)return;lw=innerWidth;lh=innerHeight;resize();build()});
/* ---------- drawing ---------- */
// the colours behind everything are drawn here too: moving layers of the page would cost a weak computer more than the scene itself
const room=D.room.map(r=>r.map(c=>new Color(c))),roomU={a:{value:new Color},b:{value:new Color}};{const o=mesh(rect(2,2),new ShaderMaterial({depthTest:false,depthWrite:false,uniforms:roomU,vertexShader:'varying vec2 v;void main(){v=vec2(position.x,-position.y)*.5+.5;gl_Position=vec4(position.xy,0.,1.);}',fragmentShader:'uniform vec3 a,b;varying vec2 v;void main(){vec3 c=vec3(.0275,.0275,.051);c=mix(c,b,max(0.,1.-length((v-vec2(.85,-.05))/vec2(.60,.50))));c=mix(c,a,max(0.,1.-length((v-vec2(.5,1.08))/vec2(.75,.60))));c+=(fract(52.9829*fract(dot(gl_FragCoord.xy,vec2(.06711,.00584))))-.5)/200.;gl_FragColor=vec4(c,1.);}'}),scene);o.renderOrder=-10;o.frustumCulled=false}
let mx=0,my=0,cx=0,cy=0,acc=[],last=0,good=0,wasLive=false,drawn=0,drawAt=0;
if(!weak&&!less&&matchMedia('(hover:hover)').matches)addEventListener('pointermove',e=>{mx=e.clientX/innerWidth-.5;my=e.clientY/innerHeight-.5},{passive:true});
const V=new Vector3,lookAll=tints.length-1;
function place(n,s){let x=s.x,y=s.y,z=s.z,rx=s.rx,ry=s.ry,rz=s.rz,kk=s.k,al=s.o,li=s.l;
 if(home[n])li=L.on*I.on;
 else if(n[0]==='w'){const i=+n[2],e=((i-F.fs+6)%4)-2,g=clamp(e,-1,1);al=clamp(F.fan*1.4-Math.abs(e)*.12,0,1)*clamp((1.9-Math.abs(e))*2,0,1);x=(e*(wide?9.4:8)-Math.sin(clamp(e,-1,1)*Math.PI)*1.2)*dir;y=(wide?4.5:5)-(1-F.fan)*9;z=-Math.abs(e)*6;rx=(1-F.fan)*.5;ry=-(g*.62+Math.sin(g*Math.PI)*.42)*dir;kk=wide?.95:.84;li=1-Math.min(.6,Math.abs(e)*.42)}
 return[x,y,z,rx,ry,rz,kk,al,li]}
function frame(time){const dt=last?time-last:16;last=time;const moving=Math.abs(mx-cx)+Math.abs(my-cy)>.002;
 if(!(st.dirty||st.idle||moving)||document.hidden){drawAt=0;return}if(!st.dirty&&!moving&&time-drawAt<(phone?30:14))return;const live=st.dirty; // between scrolls a phone rests at half the pace
 cx+=(mx-cx)*.05;cy+=(my-cy)*.05;if(st.idle)st.time+=Math.min(dt,50)/1000;const t=st.time;st.dirty=false;
 // room light
 const k=clamp(F.look,0,lookAll),a=Math.min(lookAll-1,k|0),m=k-a;TA.value.lerpColors(tints[a][0],tints[a+1][0],m);TB.value.lerpColors(tints[a][1],tints[a+1][1],m);
 roomU.a.value.lerpColors(room[a][0],room[a+1][0],m);roomU.b.value.lerpColors(room[a][1],room[a+1][1],m);
 // camera
 const f=far**C.p;V.set(C.x-C.tx,C.y-C.ty,C.z-C.tz).multiplyScalar(f);const st0=(1-I.open)*clamp(1-tl.time()*2.5,0,1);if(st0>0){V.x+=((wide?-9:-5)*dir-V.x)*st0;V.y+=((wide?-1.2:1)-V.y)*st0;V.z+=((wide?19:26)*f-V.z)*st0}const yaw=(cx*.16+Math.sin(t*.31)*.018)*(C.p<.8?.5:1),c=Math.cos(yaw),s=Math.sin(yaw);cam.position.set(C.tx+V.x*c+V.z*s,C.ty+V.y-cy*3*f*(C.p<.8?.25:1)+Math.sin(t*.43)*.16*(C.p<.8?.4:1),C.tz-V.x*s+V.z*c);cam.lookAt(C.tx,C.ty,C.tz);
 cam.setViewOffset(size[0],size[1],-C.sx*size[0],-C.sy*size[1],size[0],size[1]);
 // the laptop
 const open=L.open*I.open,on=L.on*I.on;lap.visible=L.y>-22;lap.position.y=L.y;lap.rotation.set(L.rx,L.ry,0);lid.rotation.x=(90-106*open)*Math.PI/180;screenU.l.value=on;deck.material.uniforms.glow.value=on;badge.material.uniforms.l.value=.3+F.logo*.8;
 for(const n of names){const p=P[n],o=p.m,[x,y,z,rx,ry,rz,kk,al,li]=place(n,p.s);
  o.visible=al>.01&&(!home[n]||lap.visible||p.s.z>1);if(!o.visible)continue;o.position.set(x,y,z);o.rotation.set(rx,ry,rz);o.scale.setScalar(kk);o.updateMatrix();const M=o.material,tr=al<.995;if(M.transparent!==tr){M.transparent=tr;M.depthWrite=!tr}M.uniforms.o.value=al;M.uniforms.l.value=li}
 // the folders; the three around the laptop come out as its screen lights up
 {const w=clamp(1-tl.time()*3,0,1),e=I.on<1&&w?clamp((I.on-.35)*1.55,0,1):1;if(e<1){const b=e*(2-e),k0=H.slice(0,3).map(h=>[h.x,h.y,h.z,h.k,h.ry]);H.slice(0,3).forEach((h,i)=>{const s=clamp(b*1.5-i*.22,0,1),q=1-(1-s)**3;h.x*=q;h.y=5+(h.y-5)*q;h.z=-4+(h.z+4)*q;h.k*=q;h.ry+=(1-q)*3*dir});folders(t);H.slice(0,3).forEach((h,i)=>{[h.x,h.y,h.z,h.k,h.ry]=k0[i]})}else folders(t)}
 seaM.visible=F.rise>.005;ocean.W.rise.value=F.rise;ocean.W.wave.value=F.wave;ocean.W.t.value=t;
 tags.forEach((g,i)=>{const h=H[i],a=clamp(F.tag*2.2-i*.24,0,1);g.visible=a>.01;if(!g.visible)return;g.material.uniforms.o.value=a;g.position.set(h.x,h.y-(wide?2.22:1.92),h.z+.5);g.quaternion.copy(cam.quaternion);g.scale.setScalar(wide?1:.86)});
 marks.forEach((g,i)=>{const s=P['z'+i].s,a=clamp(F.mk*2-i*.25,0,1);g.visible=a>.01;if(!g.visible)return;g.material.uniforms.o.value=a;g.position.set(s.x,s.y-P['z'+i].h/2-.62,s.z);g.quaternion.copy(cam.quaternion)});
 wheel.visible=F.wh>.01;if(wheel.visible){wheelU.o.value=F.wh;wheelU.r.value=F.wr;wheelU.p.value=F.wp;wheel.position.set(0,5,-.6);wheel.quaternion.copy(cam.quaternion);wheel.scale.setScalar((wide?1:.80)*(1+(1-F.wh)*(F.wr>.99?.6:0)))}
 wall.visible=F.wall>.01;wallU.r.value=F.wall;wallU.o.value=clamp(F.wall*3,0,1)*.92;wallU.s.value=F.ws+t*.05;
 forms.forEach((m,i)=>{const w=clamp(F.ring*1.5-i*.05,0,1),u=clamp(F.ring-1,0,1),e=1-(1-w)**3,an=(i-F.rs+Math.sin(t*.4)*.05)/8*6.2832,R=(wide?10.4:7.4)*(2.4-1.4*e+u*1.6),zz=Math.cos(an)*R*.86;m.visible=F.ring>.01&&e*(1-u)>.01;if(!m.visible)return;const n=clamp((zz+R)/(R*1.86),0,1);m.position.set(Math.sin(an)*R*dir,(wide?5.6:7)-n*1.6-(1-e)*9+Math.sin(t*.8+i)*.12,zz-(wide?3:2));m.scale.setScalar((wide?.86:.92)*(.62+.50*n*n));m.material.uniforms.o.value=clamp(e*(1-u)*(.25+n*1.1),0,1);m.material.uniforms.l.value=.35+.70*n});
 usb.visible=F.usb>.01&&F.usb<1.99;if(usb.visible){const e=Math.min(F.usb,1),u=Math.max(0,F.usb-1);usb.position.set((-1.4+(1-e)*-14)*dir,(wide?5.2:5.8)+(1-e)*10+u*16,.4+u*8);usb.rotation.set(-.12+(1-e)*1.2-u*.8,(.42+(1-e)*2.4)*dir+Math.sin(t*.5)*.05,(.30+(1-e)*.6)*dir);usb.scale.setScalar(wide?.78:.72)}{const a=1-F.ux;drive.visible=a>.01&&F.usb>.5;drive.material.uniforms.o.value=a;drive.position.set(H[0].x,H[0].y-2.35,H[0].z+.6);drive.quaternion.copy(cam.quaternion);drive.scale.setScalar(wide?1:.88)}
 // light
 logoU.o.value=F.logo*.5;logoGlow.visible=lap.visible&&F.logo>.3;haloU.o.value=F.halo*(.25+.75*I.on);haloU.s.value=F.hs;haloU.p.value.set(0,F.hy,-7);halo.visible=true;dustU.t.value=t+F.flow;
 renderer.render(scene,cam);drawn++;
 // the quality was chosen before the start; it drops while moving only if it must, and rises only at rest, where a change is not felt
 if(!live)acc.length=0;else if(wasLive&&dt<250){acc.push(dt);if(acc.length>=24){const m=[...acc].sort((x,y)=>x-y),avg=m.slice(0,20).reduce((x,y)=>x+y)/20;acc=[];st.fps=1000/avg;
  // a steady 30 a second while the drawing itself is quick is the browser saving the battery, not a slow device
  const saving=m[2]>30&&m[17]<37&&st.cost*(st.scale/.5)**2<16;
  if(saving)good=0;else if(avg>20){good=0;if(st.scale>st.min){st.scale=Math.max(st.min,st.scale*(avg>28?.68:.82));st.drops=(st.drops||0)+1;apply()}else if(!st.light){st.light=true;dust.visible=false;0}else return giveUp()}else if(avg<17.2)good++}}
 if(!live&&good>6&&st.scale<1&&!st.drops){good=0;st.scale=Math.min(1,st.scale*1.15);apply()}
 wasLive=live;
 drawAt=time}
// draws the two heaviest scenes out of sight and picks the resolution this device can hold
function tune(){const gl=renderer.getContext(),px=new Uint8Array(4),p0=tl.progress(),i0={...I};Object.assign(I,{open:1,on:1});let worst=0;st.scale=.5;apply(); // on a small picture, so that it is quick on a slow device
 for(const at of [1.9,2.6,7.4]){tl.progress(at/LEN);let best=1e3;for(let n=0;n<5;n++){st.dirty=true;const a=performance.now();frame(a);gl.readPixels(0,0,1,1,gl.RGBA,gl.UNSIGNED_BYTE,px);if(n)best=Math.min(best,performance.now()-a);if(n&&best>40)break}worst=Math.max(worst,best)}
 st.cost=worst;tl.progress(p0,true);Object.assign(I,i0);const room=phone?10:12;st.scale=Math.max(st.min,Math.min(1,.5*Math.sqrt(room/worst)));apply();if(worst>(phone?14:12))return true;if(worst>8){st.light=true;dust.visible=false;0}
 last=0;drawAt=0;acc=[];good=0;wasLive=false;st.dirty=true}
function ready(){resize();build();
 // send everything to the graphics card now, not in the middle of the scroll
 renderer.initTexture(tex.A);renderer.initTexture(tex.B);renderer.initTexture(tex.C);renderer.initTexture(tex.D);scene.traverse(o=>{o.userData.v=o.visible;o.visible=true});renderer.compile(scene,cam);renderer.render(scene,cam);scene.traverse(o=>{o.visible=o.userData.v});
 if(tune()&&!q.has('3d'))return giveUp();renderer.setAnimationLoop(frame);started();const go=()=>{st.dirty=true};
 if(still||q.has('rec'))Object.assign(I,{open:1,on:1});else gsap.timeline({onUpdate:go}).to(I,{open:1,duration:2.3,ease:'power2.inOut'},.45).to(I,{on:1,duration:2.2,ease:'none'},.35)}
let mover;const view={time:()=>tl.time(),play(t,rate){mover?.kill();mover=gsap.to(tl,{time:t,duration:Math.abs(t-tl.time())*K*(t<tl.time()?.62:1)/rate,ease:'none'})},hurry(){mover?.timeScale(2)},set:async t=>{mover?.kill();tl.time(t);st.dirty=true}};
if(q.has('test')||q.has('info'))window.TM={frame,apply,rec(t,s){st.idle=false;st.time=s;tl.time(t);st.dirty=true;frame(performance.now())},tune,len:LEN,F,C,st,renderer,drawn:()=>drawn,tl:()=>tl,I};
return begun.then(()=>view)}