
(()=>{
"use strict";
const box=document.getElementById("owlGadget");
if(!box)return;
const book=document.getElementById("owlGadgetBook"), coffee=document.getElementById("owlGadgetCoffee"), label=document.getElementById("owlGadgetLabel"), button=document.getElementById("owlGadgetPause");
const mq=matchMedia("(prefers-reduced-motion: reduce)");
let onscreen=false,hostHidden=false,paused=false,stopped=false,lastApply=-Infinity,optUntil=0,coffeeUntil=0,cycle=0,edition=0,timer=0,animations=[];
const live=()=>onscreen&&!document.hidden&&!hostHidden&&!paused&&!stopped;

const penCanvas=document.getElementById("owlGadgetInk");
const ctx=penCanvas.getContext("2d",{willReadFrequently:true});
let penFrames=null, penTimer=0, penAt=-1;
function penPrepare(){
 if(penFrames||!book.naturalWidth||!ctx)return;
 const W=627,H=627,X=158,Y=363,R=159,B=152;
 penCanvas.width=W;penCanvas.height=H;ctx.drawImage(book,0,0,W,H);
 const src=ctx.getImageData(X,Y,R,B);
 // Local deformation: only the writing hand, pen and the edge of the cuff move.
 const poses=[[0,0,0],[10,-3,.055],[20,-2,.09],[29,-1,.12],[37,0,.15],[20,-12,.055],[7,-9,.025]];
 const ease=(a,b,n)=>{const t=Math.max(0,Math.min(1,(n-a)/(b-a)));return t*t*(3-2*t);};
 penFrames=poses.map(([dx,dy,angle],i)=>{
  if(!i)return src;
  const out=ctx.createImageData(R,B);
  for(let y=0;y<B;y++)for(let x=0;x<R;x++){
   const u=x+X,v=y+Y;
   const weight=ease(159,192,u)*(1-ease(275,315,u))*ease(367,385,v)*(1-ease(492,512,v));
   const a=(v-465)*angle,b=(u-186)*angle;
   const sx=Math.max(0,Math.min(R-1.001,x-(dx-a)*weight)),sy=Math.max(0,Math.min(B-1.001,y-(dy+b)*weight));
   const ix=Math.floor(sx),iy=Math.floor(sy),fx=sx-ix,fy=sy-iy, o=(y*R+x)*4,p=(iy*R+ix)*4;
   for(let c=0;c<4;c++)out.data[o+c]=(src.data[p+c]*(1-fx)+src.data[p+4+c]*fx)*(1-fy)+(src.data[p+4*R+c]*(1-fx)+src.data[p+4*R+4+c]*fx)*fy;
  }
  return out;
 });
}
function penFrame(i){
 if(i===penAt)return;
 penAt=i;ctx.putImageData(penFrames[i],158,363);penCanvas.dataset.frame=String(i);
}
function penStop(){
 clearTimeout(penTimer);penTimer=0;
 if(penFrames&&penAt>=0)penFrame(0);
 penCanvas.hidden=true;
 if(box.dataset.mode!=="coffee")book.hidden=false;
}
function penStart(low){
 try{penPrepare();}catch{return;}
 if(!penFrames)return;
 const v=edition;let pos=0;
 const order=low?[0,1,2,1,0,0,1,2,0]:[0,1,2,3,4,4,5,6,0,1,2,3,4,5,6,0,0,0];
 const tick=()=>{
  if(v!==edition||!live())return;
  penFrame(order[pos++%order.length]);
  penTimer=setTimeout(tick,low?175:90);
 };
 book.hidden=true;penCanvas.hidden=false;tick();
}

function halt(){penStop();clearTimeout(timer);timer=0;animations.forEach(a=>a.cancel());animations=[];edition++;}
function animate(el,keyframes,ms){if(live()&&el.animate)animations.push(el.animate(keyframes,{duration:ms,easing:"ease-in-out",fill:"none"}));}
function show(mode){
 if(box.dataset.mode===mode)return;
 box.dataset.mode=mode; book.hidden=mode==="coffee"; coffee.hidden=mode!=="coffee";
 label.textContent=mode==="coffee"?"Coffee Break":mode==="opt"?"Optimizing":"Writing";
}
function render(){
 halt();
 const now=Date.now(), low=mq.matches, v=edition;
 if(!live()){show("read");return;}
 const mode=now<optUntil?"opt":now<coffeeUntil?"coffee":"read";
 show(mode);
 if(mode==="opt"){
  animate(label,[{opacity:.62},{opacity:1},{opacity:.79}],low?440:800);
  animate(book,[{transform:"translateY(0)"},{transform:"translateY(-"+(low?1:4)+"px)"},{transform:"translateY(0)"}],low?440:800);
  timer=setTimeout(render,Math.max(16,optUntil-now));return;
 }
 if(mode==="coffee"){
  const a=low?1:5, tilt=low?.35:2.8;
  animate(coffee,[{transform:"translateY("+a+"px) rotate("+tilt+"deg)"},{transform:"translateY(0) rotate(0)",offset:.29},{transform:"translateY(-1px) rotate(-.3deg)",offset:.66},{transform:"translateY("+a+"px) rotate("+tilt+"deg)"}],low?1500:2250);
  timer=setTimeout(render,Math.max(16,coffeeUntil-now));return;
 }
 penStart(low);
 timer=setTimeout(()=>{if(v!==edition||!live())return;if(++cycle%(low?5:3)===0)coffeeUntil=Date.now()+(low?1650:2450);render();},low?7900:4800);
}
function accept(m){
 if(m?.uiHidden!==undefined){const next=m.uiHidden===true;if(next!==hostHidden){hostHidden=next;render();}}
 const event=m?.autoObserve;if(!event)return;
 if(event.state==="stopped"||event.state==="failed"){stopped=true;optUntil=coffeeUntil=0;render();return;}
 if(stopped&&["preparing","waiting","running","observation","applied"].includes(event.state)){stopped=false;render();}
 const t=event.ts, now=Date.now();
 if(event.state!=="applied"||typeof t!=="number"||!Number.isFinite(t)||t<=lastApply||now-t>5000||t-now>1000)return;
 lastApply=t;
 if(!live())return;
 optUntil=now+2350;coffeeUntil=0;render();
}
button.addEventListener("click",()=>{paused=!paused;optUntil=coffeeUntil=0;button.setAttribute("aria-pressed",String(paused));button.textContent=paused?"Resume animation":"Pause animation";render();});
const observer=new IntersectionObserver(([entry])=>{const next=entry.isIntersecting;if(next!==onscreen){onscreen=next;render();}},{threshold:0});
observer.observe(box);
document.addEventListener("visibilitychange",render);
mq.addEventListener("change",render);
window.chrome?.webview?.addEventListener("message",e=>accept(e.data));
addEventListener("pagehide",()=>{halt();observer.disconnect();},{once:true});
})();
