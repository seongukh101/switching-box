
(function(root){
"use strict";
const num=(v,a,b)=>typeof v==="number"&&Number.isFinite(v)&&v>=a&&v<=b;
function createPressure(){
 let rows=[],last=null,ramSince=null,hotSince=null,coolSince=null,deferred=false,note="",gap=false,spike=null,cpuPressure=false,ramReview=false;
 function reset(keepSpike=false){if(!keepSpike)spike=null;cpuPressure=ramReview=false;rows=[];last=null;ramSince=hotSince=coolSince=null;deferred=false;note="";gap=false;}
 function result(){return {deferred,note,gap,spike,cpuPressure,ramReview};}
 function tick(s,now,active){
  if(!active){reset();return result();}
  if(!num(now,0,9e15)||!s||!num(s.cpu,0,100)||!num(s.ram,0,100)||!num(s.commit,0,100)||
     !num(s.free,0,100000)||!num(s.total,1,100000)||s.free>s.total||(last!==null&&(now<=last||now-last>4500))){
   reset(true);gap=true;note="Missing samples · No action";return result();
  }
  gap=false;last=now;
  if(s.cpu>=95)spike=Object.freeze({ts:now,cpu:s.cpu,ram:s.ram,free:s.free,ssd:num(s.ssd,0,100)?s.ssd:null});
  rows.push({ts:now,s});rows=rows.filter(r=>now-r.ts<=24500);
  const windowStart=now-20000;
  function duration(check){
   if(rows.length<2||rows[0].ts>windowStart)return 0;
   let sum=0;
   for(let i=1;i<rows.length;i++)if(check(rows[i-1].s)&&check(rows[i].s)){
    sum+=Math.max(0,rows[i].ts-Math.max(rows[i-1].ts,windowStart));
   }
   return sum;
  }
  ramSince=s.ram>=80?(ramSince??now):null;
  hotSince=s.commit>=95?(hotSince??now):null;
  coolSince=s.commit<92?(coolSince??now):null;
  if(!deferred&&hotSince!==null&&now-hotSince>=5000){deferred=true;}
  if(deferred&&coolSince!==null&&now-coolSince>=5000){deferred=false;}
  const ramPressure=duration(x=>x.free<=Math.min(3,Math.max(1,x.total*.1)))>=15000;
  cpuPressure=duration(x=>x.cpu>=85)>=15000;
  // Total disk activity is not a memory-page-read counter.
  const ramWindow=rows.filter(r=>r.ts>=windowStart);
  ramReview=duration(x=>x.ram>=85)>=20000&&ramWindow.length>=3&&
   s.free<=Math.min(3,Math.max(1,s.total*.1))&&ramWindow[0].s.free-s.free>=0.25;
  note=deferred?"Low commit headroom · Reporting paused":
   cpuPressure?"Sustained CPU load · Monitoring":
   ramReview?"RAM above 85% and falling headroom · Investigating":
   ramPressure?"Persistently low available RAM · Monitoring":
   ramSince!==null&&now-ramSince>=3000?"RAM above 80% · Monitoring":
   "No action · Monitoring";
  return result();
 }
 return {tick,reset,result};
}
function createReportQueue(write){
 let latest=null;
 return {
  request(view,defer){latest=view;if(!defer){const next=latest;latest=null;write(next);return true;}return false;},
  flush(){if(latest!==null){const next=latest;latest=null;write(next);return true;}return false;},
  clear(){latest=null;},pending(){return latest!==null;}
 };
}
const api={createPressure,createReportQueue};
if(typeof module==="object"&&module.exports) module.exports=api;
else root.SbPressure=api;
})(globalThis);
