// A folder of the program as a solid thing: a back with a tab, paper, and a front that opens. One drawing serves the few large
// folders and the sea of hundreds.
import {ShaderMaterial,InstancedBufferGeometry,InstancedBufferAttribute,BufferAttribute,DoubleSide,DynamicDrawUsage} from 'three';
const arc=(pts,n)=>{ // round corners: every point carries its radius
 const o=[],N=pts.length;pts.forEach(([x,y,r],i)=>{const a=pts[(i+N-1)%N],b=pts[(i+1)%N],u=[a[0]-x,a[1]-y],v=[b[0]-x,b[1]-y],lu=Math.hypot(...u),lv=Math.hypot(...v);u[0]/=lu;u[1]/=lu;v[0]/=lv;v[1]/=lv;
  const an=Math.acos(Math.max(-1,Math.min(1,u[0]*v[0]+u[1]*v[1]))),t=Math.min(r/Math.tan(an/2),lu*.49,lv*.49),p=[x+u[0]*t,y+u[1]*t],q=[x+v[0]*t,y+v[1]*t];
  for(let k=0;k<=n;k++){const s=k/n,m=1-s;o.push([p[0]*m*m+2*x*m*s+q[0]*s*s,p[1]*m*m+2*y*m*s+q[1]*s*s])}});return o};
const BACK=[[-5,0,.7],[5,0,.7],[5,7.1,.75],[.5,7.1,.5],[-.7,8.3,.6],[-5,8.3,.75]],PAPER=[[-4.35,.4,.3],[4.35,.4,.3],[4.35,6.75,.35],[-4.35,6.75,.35]],FRONT=[[-5.05,0,.8],[5.05,0,.8],[5.05,6.05,.8],[-5.05,6.05,.8]];
function geometry(n,K){const p=[],nn=[],pt=[],ix=[];
 const add=(pts,z0,z1,b,part)=>{const O=arc(pts,n),N=O.length,first=p.length/3,nor=O.map((_,i)=>{const a=O[(i+N-1)%N],c=O[(i+1)%N],x=c[1]-a[1],y=a[0]-c[0],l=Math.hypot(x,y)||1;return[x/l,y/l]});
  const row=(a,z)=>{const e=b*(1-Math.cos(a));O.forEach(([x,y],i)=>{p.push(x-nor[i][0]*e,y-nor[i][1]*e,z);nn.push(nor[i][0]*Math.cos(a),nor[i][1]*Math.cos(a),Math.sin(a));pt.push(part)})};
  for(let k=0;k<K;k++){const a=-Math.PI/2+k/(K-1)*Math.PI/2;row(a,z0+b+Math.sin(a)*b)}for(let k=0;k<K;k++){const a=k/(K-1)*Math.PI/2;row(a,z1-b+Math.sin(a)*b)}
  for(let k=0;k<2*K-1;k++)for(let i=0;i<N;i++){const j=(i+1)%N,A=first+k*N+i,B=first+k*N+j;ix.push(A,B,A+N,B,B+N,A+N)}
  for(const s of[-1,1]){const c=p.length/3,o=first+(s<0?0:(2*K-1)*N);p.push(-.4,3,s<0?z0:z1);nn.push(0,0,s);pt.push(part);const cap=p.length/3;for(let i=0;i<N;i++){p.push(...p.slice((o+i)*3,(o+i)*3+3));nn.push(0,0,s);pt.push(part)}for(let i=0;i<N;i++)ix.push(c,cap+i,cap+(i+1)%N)}};
 add(BACK,-.75,-.3,.12,0);add(PAPER,-.22,.02,.04,1);add(FRONT,.12,.62,.16,2);
 const g=new InstancedBufferGeometry;g.setAttribute('position',new BufferAttribute(new Float32Array(p),3));g.setAttribute('normal',new BufferAttribute(new Float32Array(nn),3));g.setAttribute('part',new BufferAttribute(new Float32Array(pt),1));g.setIndex(ix);return g}
const VS=`attribute float part;varying vec3 N,E;varying vec2 q;varying float pt,fz;
 vec3 turn(vec3 v,vec3 r){float c=cos(r.x),s=sin(r.x);v.yz=vec2(v.y*c-v.z*s,v.y*s+v.z*c);c=cos(r.y);s=sin(r.y);v.xz=vec2(v.x*c+v.z*s,-v.x*s+v.z*c);c=cos(r.z);s=sin(r.z);v.xy=vec2(v.x*c-v.y*s,v.x*s+v.y*c);return v;}
 void bend(inout vec3 p,inout vec3 n,float open,float up){if(part>1.5){float c=cos(open),s=sin(open);vec2 o=vec2(.1,.1);p.yz-=o;p.yz=vec2(p.y*c-p.z*s,p.y*s+p.z*c)+o;n.yz=vec2(n.y*c-n.z*s,n.y*s+n.z*c);}else if(part>.5)p.y+=up;p.y-=3.9;}`;
const FS=`uniform sampler2D d,ph;uniform vec3 ta,tb;varying vec3 N,E,A,B;varying vec2 q;varying float pt,fz,li;varying vec4 S;varying float md;
 void main(){vec3 n=normalize(N),v=normalize(E);if(dot(n,v)>0.)n=-n;float g=clamp(.5+q.x*.062-(q.y-3.4)*.075,0.,1.);vec3 b=mix(A,B,g),c;
 if(pt<.5)c=b*.60;else if(pt<1.5)c=vec3(.90,.94,1.);else c=mix(b,vec3(1.),.02+.24*smoothstep(1.,6.2,q.y));
 float face=step(.95,fz)*step(1.5,pt);
 if(face>.5&&md>1.5){vec2 u=vec2(q.x/10.1+.5,.5-(q.y-3.)/6.1*.82);c=texture2D(ph,S.xy+clamp(u,.01,.99)*S.zw).rgb*1.02;}
 else if(face>.5&&md>.5){vec2 u=(q-vec2(0.,2.95))/3.5+.5;vec2 in_=step(vec2(0.),u)*step(u,vec2(1.));vec4 s=texture2D(d,S.xy+vec2(u.x,1.-u.y)*S.zw)*in_.x*in_.y;c=c*(1.-s.a)+s.rgb*1.04;}
 float df=dot(n,normalize(vec3(-.42,.62,.66)))*.5+.5;c*=.42+.74*df*df;
 vec3 r=reflect(v,n);float t=r.x*.55+r.y*.75;c+=(smoothstep(.35,.60,t)*smoothstep(1.02,.72,t))*.16*(.5+b)*(1.-.6*face);
 float f=pow(1.-max(0.,dot(n,-v)),3.);c+=mix(tb,ta,.5+.5*n.x)*f*.55+mix(b,vec3(1.),.35)*(1.-step(.95,abs(fz)))*smoothstep(.2,.9,n.y)*.30;
 gl_FragColor=vec4(c*li,1.);}`;
const inst=(g,o,n)=>{const r={};for(const k in o){const a=new InstancedBufferAttribute(new Float32Array(n*o[k]),o[k]);a.setUsage(DynamicDrawUsage);g.setAttribute(k,a);r[k]=a}g.instanceCount=n;return r};
// the few large ones: each has a place of its own
export function few(n,U){const g=geometry(7,5),a=inst(g,{iP:4,iR:4,iA:4,iB:4,iS:4},n);
 const m=new ShaderMaterial({side:DoubleSide,uniforms:U,vertexShader:VS+`attribute vec4 iP,iR,iA,iB,iS;varying vec3 A,B;varying vec4 S;varying float li,md;void main(){vec3 p=position,n=normal;q=p.xy;pt=part;fz=n.z;bend(p,n,iR.w,iB.w);p=turn(p*iP.w,iR.xyz)+iP.xyz;n=turn(n,iR.xyz);A=iA.rgb;B=iB.rgb;S=iS;md=floor(iA.w);li=fract(iA.w)*2.;vec4 e=viewMatrix*vec4(p,1.);E=e.xyz;N=mat3(viewMatrix)*n;gl_Position=projectionMatrix*e;}`,fragmentShader:FS});
 return{g,m,a}}
// the sea: hundreds in rows, which rise together and take their look as a wave runs over them
export function sea(cols,rows,looks,U,dir){const g=geometry(2,2),n=cols*rows,a=inst(g,{iP:4,iA:3,iB:3,iS:4},n);let i=0;
 for(let r=0;r<rows;r++)for(let c=0;c<cols;c++,i++){const h=Math.abs(Math.sin(i*91.7)*4375.5)%1,k=looks[Math.floor(h*looks.length)];a.iP.array.set([(c-(cols-1)/2+(r%2)*.5)*2.35,11-r*2.7,h,c*1.7+r*.9],i*4);a.iA.array.set(k.a,i*3);a.iB.array.set(k.b,i*3);a.iS.array.set(k.s,i*4)}
 const W={...U,rise:{value:0},wave:{value:0},t:{value:0}};
 const m=new ShaderMaterial({side:DoubleSide,uniforms:W,vertexShader:VS+`attribute vec4 iP,iS;attribute vec3 iA,iB;uniform float rise,wave,t;varying vec3 A,B;varying vec4 S;varying float li,md;
 void main(){vec3 p=position,n=normal;q=p.xy;pt=part;fz=n.z;float D=length(vec2(iP.x+${(16*dir).toFixed(1)},(iP.y-11.)*.8))/52.;float e=clamp(rise*2.-D*1.-iP.z*.15,0.,1.);e=1.-pow(1.-e,3.);float w=clamp((wave*1.35-D)*4.5-iP.z*.25,0.,1.);w=w*w*(3.-2.*w);float hop=sin(w*3.14159);
 bend(p,n,.10+hop*.9,hop*2.2);vec3 r=vec3(-.10,w*6.28318+${(.22*dir).toFixed(2)}+.05*sin(t*.7+iP.w),0.);p=turn(p*.178,r);n=turn(n,r);p+=vec3(iP.x,-1.1+hop*1.25+.16*sin(t*.9+iP.w)-(1.-e)*(16.+iP.z*6.),iP.y);
 float k=step(.5,w);A=mix(vec3(1.,.80,.30),iA,k);B=mix(vec3(.96,.70,.18),iB,k);S=iS;md=k;li=mix(.55,1.,smoothstep(-44.,2.,iP.y))+hop*.35;vec4 E4=viewMatrix*vec4(p,1.);E=E4.xyz;N=mat3(viewMatrix)*n;gl_Position=projectionMatrix*E4;}`,fragmentShader:FS});
 return{g,m,W,n}}
