"use strict";
const $=selector=>document.querySelector(selector);
const all=selector=>[...document.querySelectorAll(selector)];
const icons={
  play:"M6 4L20 12 6 20Z",pause:"M6 4h4v16H6zM14 4h4v16h-4z",
  forward:"M4 5l11 7-11 7zM17 5h2v14h-2z",back:"M20 5L9 12l11 7zM5 5h2v14H5z",
  wave:"M2 8q5-6 10-1t10-1M2 13q5-6 10-1t10-1M2 18q5-6 10-1t10-1",
  pulse:"M3 10v4m4-8v12m5-16v20m5-15v10m4-7v4",
  film:"M3 5h18v14H3zM3 9h18M8 5l2 4M15 5l2 4",
  star:"M11 3q0 9 9 9-9 0-9 9 0-9-9-9 9 0 9-9M19 2v6m-3-3h6",
  moon:"M20 15A9 9 0 0 1 9 3a9 9 0 1 0 11 12z",
  monitor:"M3 4h18v13H3zM12 17v4m-4 0h8",
  sun:"M17 12a5 5 0 1 0-10 0 5 5 0 1 0 10 0M12 2v2m0 16v2M2 12h2m16 0h2M5 5l1 1m12 12 1 1M5 19l1-1M18 6l1-1",
  expand:"M3 9V3h6m6 0h6v6m0 6v6h-6m-6 0H3v-6",
  shrink:"M9 3v6H3m12-6v6h6M3 15h6v6m6 0v-6h6",
  download:"M12 3v12m-5-5 5 5 5-5M4 15v5h16v-5",
  arrow:"M5 19 19 5M6 5h13v13",
  mute:"M3 9h4l5-5v16l-5-5H3zM16 9l6 6m-6 0 6-6",
  sound:"M3 9h4l5-5v16l-5-5H3zM16 9q3 3 0 6m3-9q6 6 0 12",
  reset:"M3 5v6h6M4 10a8.5 8.5 0 1 1 1 7"
};
function icon(name){
  return '<svg aria-hidden="true" viewBox="0 0 24 24" fill="'+(["play","pause","forward","back"].includes(name)?"currentColor":"none")+'" stroke="currentColor" stroke-width="1.7" stroke-linecap="round" stroke-linejoin="round"><path d="'+icons[name]+'"/></svg>';
}
all("[data-icon]").forEach(el=>el.outerHTML=icon(el.dataset.icon));
const poster=location.search==="?cover";
document.body.classList.toggle("poster",poster);
const stage=$("#stage"),canvas=$("#visual"),ctx=canvas.getContext("2d"),edge=$("#edge"),glow=edge.getContext("2d");
const palettes={
  "Album art":["#ffae8e","#a58eff"],Nebula:["#52dfff","#ff72d6"],Lagoon:["#29fadb","#3277ff"],
  Sunset:["#ffbf53","#ff376b"],Orchid:["#ea91ff","#7154ff"],Citrus:["#deff55","#34ec91"],
  Custom:["#a0fcba","#47adff"],Spectrum:["#36f3dd","#469aff","#ac74ff","#ff5ba6","#ffb13c","#bbff60"]
};
let palette="Nebula",scene="Aurora",mode="Music sync",style="Word sync",theme="Spectrum",album=false,compact=false;
const lessMotion=matchMedia("(prefers-reduced-motion: reduce)");
const artActive=()=>!live&&(scene==="Cover"||(scene==="Constellation"&&$("#starArt").checked));
let route="Both";
const sweeping=()=>!live&&route!=="Off"&&!lessMotion.matches;
const lines=["The city falls quiet","We follow the lights","All the way home","Under violet skies",
  "The rhythm takes us","Beyond the skyline","The stars drift closer","Until the morning"];
let time=5.3,playing=!poster&&!matchMedia("(prefers-reduced-motion: reduce)").matches;
let last=performance.now(),phase=0,travel=0,w=0,h=0,media=null,blob=null;
let audio,master,beatIndex=-1;
const v={};
function controls(id,...fields){
  for(const [key,title,min,max,val,unit="%"] of fields){
    const row=document.createElement("label");
    row.className="range";
    row.innerHTML='<span class="row">'+title+'<output></output></span><input type="range" aria-label="'+title+'" min="'+min+'" max="'+max+'" value="'+val+'">';
    const slider=row.querySelector("input");
    function update(){
      const value=+slider.value;
      v[key]=value;
      row.querySelector("output").textContent=v[key]+unit;
      slider.style.setProperty("--value",100*(v[key]-min)/(max-min)+"%");
      render();
    }
    slider.oninput=()=>{
      if(id==="screenSettings") setMode("Screen sync");
      if(id==="runningSettings") $("#runner").checked=true;
      if(id==="artSettings"&&!artActive()){$("#starArt").checked=true;setScene("Constellation");}
      if(id==="starSettings") setScene("Constellation");
      update();
    };
    $( "#"+id ).append(row);
    v[key]=val;
    row.querySelector("output").textContent=val+unit;
    slider.style.setProperty("--value",100*(val-min)/(max-min)+"%");
  }
}
controls("primary",["brightness","Brightness",0,100,78],["spread","Spread",6,120,65," px"]);
controls("screenSettings",["reach","Sample reach",8,48,35],["boost","Color boost",0,100,65],
  ["intensity","Auto intensity",0,100,88],["depth","Auto depth",0,100,75]);
controls("runningSettings",["speed","Travel speed",0,100,55],["width","Trail width",5,50,18],["gain","Highlight",0,100,80]);
controls("motionSettings",["soft","Softness",0,100,55],["rim","Rim width",0,16,1," px"],["drift","Drift speed",0,100,45],
  ["reaction","Pulse depth",0,100,68],["repeat","Repeats",1,5,1,"×"]);
controls("starSettings",["count","Words in trail",1,7,7,""],["shiftSpeed","Color speed",0,100,45],["halo","Star glow",0,100,72]);
controls("artSettings",["smoke","Smoke",0,100,68],["coverLight","Cover brightness",0,100,55]);
controls("localSettings",["shade","GIF / video tint",0,100,50]);
function pressed(list,match){
  list.forEach(b=>b.setAttribute("aria-pressed",match(b)));
}
function page(name){
  pressed(all("[data-page]"),b=>b.dataset.page===name);
  for(const section of all("aside section")) section.hidden=section.id!==name;
}
all("[data-page]").forEach(b=>b.onclick=()=>page(b.dataset.page));
page("lighting");
function group(id,choices,initial,change){
  const parent=$("#"+id);
  for(const title of choices){
    const b=document.createElement("button");
    b.textContent=title;
    b.setAttribute("aria-pressed",initial===title);
    b.onclick=()=>{
      pressed([...parent.children],item=>item===b);
      change(title);
      render();
    };
    parent.append(b);
  }
}
const sides=[true,true,true,true];
["Top","Right","Bottom","Left"].forEach((name,i)=>{
  const b=document.createElement("button");
  b.textContent=name;
  b.setAttribute("aria-pressed",true);
  b.onclick=()=>{
    if(sides[i] && sides.filter(Boolean).length===1) return;
    sides[i]=!sides[i];
    b.setAttribute("aria-pressed",sides[i]);
    render();
  };
  $("#sides").append(b);
});
group("routes",["Rim","Ribbon","Both","Off"],route,x=>{
  route=x;
  if(x!=="Off")$("#on").checked=true;
});
group("styles",["Word sync","Line sync","Clock"],style,x=>{style=x;if(scene==="Constellation")setScene("Aurora");});
group("themes",["Gold","Spectrum","Album art","Palette"],theme,x=>{theme=x;setScene("Constellation");});
function setPalette(name){
  palette=name;
  $("#paletteName").textContent=name;
  pressed(all("#palettes button"),b=>b.title===name);
  $("#editColors").hidden=!["Custom","Spectrum"].includes(name);
  if(!$("#editColors").hidden) editColors("#editColors",name);
  if(scene==="Constellation" && theme!=="Palette"){
    theme="Palette";
    pressed(all("#themes button"),b=>b.textContent===theme);
  }
  render();
}
function swatch(name){return "linear-gradient(125deg,"+palettes[name].join(",")+")";}
function editColors(target,name){
  const parent=$(target);
  parent.replaceChildren();
  palettes[name].forEach((value,i)=>{
    const input=document.createElement("input");
    input.type="color";input.value=value;
    input.setAttribute("aria-label",name+" color "+(i+1));
    input.oninput=()=>{
      palettes[name][i]=input.value;
      $("#palettes [title='"+name+"']").style.background=swatch(name);
      if(target==="#six"){
        setPalette("Spectrum");
      }else if(name==="Spectrum") $("#six").children[i].value=input.value;
      render();
    };
    parent.append(input);
  });
}
for(const name in palettes){
  const b=document.createElement("button");
  b.title=name;b.setAttribute("aria-label",name);
  b.style.background=swatch(name);b.onclick=()=>setPalette(name);
  $("#palettes").append(b);
}
editColors("#six","Spectrum");
// Browser permission is requested only by the Choose button. Never send pixels or audio.
let live=null,region=null,view=null,anchor=null;
const note=$("#sourceNote").textContent;
function requestUI(){
  $("#sources").hidden=mode!=="Screen sync";
  $("#capture").hidden=!!live;
  $("#liveButtons").hidden=$("#stopCapture").hidden=!live;
  stage.classList.toggle("live",!!live);
  if(!live){
    $("#capture").disabled=!navigator.mediaDevices?.getDisplayMedia;
    text("#sourceNote",$("#capture").disabled?"Tab capture is unavailable here. Try a desktop browser or the Windows app.":note);
  }
}
// Use motion inside the surface that the visitor explicitly shared.
function detector(){
  return {until:0,next:0,previous:null,age:new Uint8Array(96*60),
    rows:new Uint16Array(60),cols:new Uint16Array(96),candidate:null};
}
function mainBand(values){
  const threshold=Math.max(3,Math.floor(Math.max(...values)/7));
  let start=0,last=-8,score=0,best=0,span=[0,0];
  for(let i=0;i<values.length;i++){
    if(values[i]<threshold)continue;
    if(i-last>4){start=i;score=0;}
    last=i;score+=values[i];
    if(score>best){span=[start,i+1];best=score;}
  }
  return span;
}
function overlap(a,b){
  if(!a||!b)return false;
  const w=Math.min(a.x+a.w,b.x+b.w)-Math.max(a.x,b.x);
  const h=Math.min(a.y+a.h,b.y+b.h)-Math.max(a.y,b.y);
  return w>0&&h>0&&w*h>.72*Math.max(a.w*a.h,b.w*b.h);
}
function locateVideo(video,state){
  const now=performance.now();
  if(now<state.next)return;
  state.next=now+130;
  if(now>=state.until)region=null;
  tiny.drawImage(video,0,0,96,60);
  const pixels=tiny.getImageData(0,0,96,60).data;
  const {age,cols,rows,previous}=state;
  state.previous=pixels;
  if(!previous)return;
  rows.fill(0);cols.fill(0);
  let changed=0;
  for(let i=0;i<age.length;i++){
    const p=i*4;
    if(Math.abs(pixels[p]-previous[p])+Math.abs(pixels[p+1]-previous[p+1])+Math.abs(pixels[p+2]-previous[p+2])>=42){
      age[i]=6;changed++;
    }else if(age[i])age[i]--;
    if(age[i])cols[i%96]++;
  }
  if(changed<30)return;
  const [x,right]=mainBand(cols);
  for(let j=0;j<60;j++)for(let i=x;i<right;i++)if(age[j*96+i])rows[j]++;
  const [y,bottom]=mainBand(rows);
  if(right-x<14||bottom-y<11||(right-x)*(bottom-y)<370)return;
  const found={x:(x+1)/96,y:(y+1)/60,w:(right-x-2)/96,h:(bottom-y-2)/60};
  if(overlap(region,found)){state.until=now+5000;return;}
  if(overlap(state.candidate,found)&&now-state.when<3000){
    region=found;state.until=now+5000;state.candidate=null;
  }else{state.candidate=found;state.when=now;}
}
function autoCrop(){
  resetCrop();
  live.detect=detector();
  $("#detect").setAttribute("aria-pressed","true");
}
$("#detect").onclick=autoCrop;
function resetCrop(){
  if(live)live.detect=null;
  $("#detect").setAttribute("aria-pressed","false");
  region=null;anchor=null;
  $("#selectCrop").hidden=true;
  $("#crop").textContent="Crop video";
  text("#sourceNote","Drag a crop to exclude page controls. Stop capture to return to the demo.");
}
function stopCapture(){
  if(!live)return;
  const {video,stream,resume}=live;
  live=null;
  stream.getTracks().forEach(track=>track.stop());
  video.pause();video.srcObject=null;
  resetCrop();
  requestUI();
  playing=resume;syncPlayback();render();
}
$("#stopCapture").onclick=stopCapture;
window.addEventListener("pagehide",stopCapture);
$("#capture").onclick=async()=>{
  let stream;
  $("#capture").disabled=true;
  try{
    stream=await navigator.mediaDevices.getDisplayMedia({
      video:{frameRate:{ideal:20,max:30},width:{ideal:1280}},audio:false,selfBrowserSurface:"exclude"
    });
    const video=document.createElement("video");
    video.muted=true;video.playsInline=true;video.srcObject=stream;
    const track=stream.getVideoTracks()[0];
    live={stream,video,resume:playing};
    track.onended=()=>{if(live?.stream===stream)stopCapture();};
    if(track.readyState==="ended"||mode!=="Screen sync"){stopCapture();return;}
    playing=false;syncPlayback();autoCrop();requestUI();
    $("#on").checked=true;
    await video.play();
  }catch(error){
    if(stream){stream.getTracks().forEach(t=>t.stop());if(live?.stream===stream)stopCapture();}
    text("#sourceNote",error.name==="NotAllowedError"?"Capture cancelled or denied. Choose a source to retry.":"Unable to load this source. Try a visible, unprotected window.");
  }finally{$("#capture").disabled=false;}
};
const cropBox=$("#selectCrop");
$("#uncrop").onclick=resetCrop;
$("#crop").onclick=()=>{
  const start=cropBox.hidden;
  resetCrop();
  if(start){
    cropBox.hidden=false;
    cropBox.firstElementChild.style.cssText="";
    $("#crop").textContent="Cancel crop";
    text("#sourceNote","Drag across the video in the preview. Esc cancels.");
    stage.scrollIntoView({block:"nearest"});
  }
};
function pointer(e){
  const box=cropBox.getBoundingClientRect();
  return [clamp((e.clientX-box.left-view.x)/view.w),clamp((e.clientY-box.top-view.y)/view.h)];
}
function drag(e){
  const [x,y]=pointer(e);
  const r={x:Math.min(x,anchor[0]),y:Math.min(y,anchor[1]),w:Math.abs(x-anchor[0]),h:Math.abs(y-anchor[1])};
  Object.assign(cropBox.firstElementChild.style,{left:view.x+r.x*view.w+"px",top:view.y+r.y*view.h+"px",width:r.w*view.w+"px",height:r.h*view.h+"px"});
  return r;
}
cropBox.onpointerdown=e=>{
  if(!view||!live)return;
  anchor=pointer(e);cropBox.setPointerCapture(e.pointerId);drag(e);
};
cropBox.onpointermove=e=>{if(anchor)drag(e);};
cropBox.onpointercancel=resetCrop;
cropBox.onpointerup=e=>{
  if(!anchor)return;
  const r=drag(e);
  resetCrop();
  if(r.w*view.w>18&&r.h*view.h>18)region=r;
};
function drawLive(){
  const video=live.video;
  if(video.readyState<2 || !video.videoWidth){view=null;return;}
  if(live.detect){
    locateVideo(video,live.detect);
    text("#sourceNote",region?"Following the moving video. Use Crop video to adjust manually.":"Waiting for video motion. Play the video or choose Crop video.");
  }
  const r=region||{x:0,y:0,w:1,h:1};
  const sw=r.w*video.videoWidth,sh=r.h*video.videoHeight;
  const scale=Math.min(w/sw,h/sh);
  const rect={x:(w-sw*scale)/2,y:(h-sh*scale)/2,w:sw*scale,h:sh*scale};
  view=rect;
  ctx.drawImage(video,r.x*video.videoWidth,r.y*video.videoHeight,sw,sh,rect.x,rect.y,rect.w,rect.h);
}
function setMode(name){
  if(name!=="Screen sync")stopCapture();
  mode=name;
  requestUI();
  $("#on").checked=true;
  pressed(all("[data-mode]"),b=>b.dataset.mode===mode);
  render();
}
function setScene(name){
  stopCapture();
  if(scene==="Local" && name!=="Local") clearMedia();
  if(name==="Cover"){album=false;compact=true;}
  else if(scene==="Cover")compact=false;
  scene=name;
  pressed(all("[data-scene]"),b=>b.dataset.scene===scene);
  render();
}
all("[data-mode]").forEach(b=>b.onclick=()=>setMode(b.dataset.mode));
all("[data-scene]").forEach(b=>b.onclick=()=>setScene(b.dataset.scene));
all("input[type=checkbox]").forEach(b=>b.onchange=()=>{
  if(b.id==="runner"&&b.checked) $("#on").checked=true;
  if(b.id==="shift"||b.id==="starArt") setScene("Constellation");
  render();
});
$("#layout").onclick=()=>{
  if(scene==="Constellation"){setScene("Cover");return;}
  if(compact)compact=false;
  else if(album){album=false;compact=true;}
  else album=true;
  render();
};
$("#artToggle").onclick=()=>{
  if(scene==="Constellation")setScene("Cover");
  else{$("#starArt").checked=true;setScene("Constellation");}
};
$("#reset").onclick=()=>location.replace(location.pathname);
function clearMedia(){
  if(media){
    media.onerror=null;
    if(media.pause) media.pause();
    media.remove();media=null;
  }
  if(blob) URL.revokeObjectURL(blob);
  blob=null;
}
$("#local").onclick=()=>$("#file").click();
$("#file").onchange=e=>{
  const file=e.target.files[0];
  if(!file) return;
  e.target.value="";
  clearMedia();
  const movie=file.type.startsWith("video/");
  media=document.createElement(movie?"video":"img");
  media.className="media";
  media.alt="";
  media.muted=true;media.loop=true;media.playsInline=true;
  media.onerror=()=>{
    clearMedia();setScene("Aurora");
    alert("Couldn’t play that file. Try a GIF or MP4 supported by this browser.");
  };
  stage.prepend(media);
  media.src=blob=URL.createObjectURL(file);
  setScene("Local");
  if(movie && playing) media.play().catch(()=>{});
};
function expandIcon(){
  const expanded=document.fullscreenElement||stage.classList.contains("expanded");
  $("#expand").innerHTML=icon(expanded?"shrink":"expand");
  $("#expand").setAttribute("aria-label",expanded?"Exit full screen":"Full screen");
}
$("#expand").onclick=async()=>{
  if(document.fullscreenElement) await document.exitFullscreen();
  else if(stage.classList.contains("expanded")) stage.classList.remove("expanded");
  else try{await stage.requestFullscreen();}catch{stage.classList.add("expanded");}
  expandIcon();
};
document.addEventListener("fullscreenchange",expandIcon);
document.addEventListener("keydown",e=>{
  if(e.key==="Escape"){stage.classList.remove("expanded");expandIcon();}
  if(live){
    if(e.key==="Escape"&&!cropBox.hidden)resetCrop();
    return;
  }
  if(e.target.matches("button,input,a"))return;
  if(e.key===" "){e.preventDefault();$("#play").click();}
  if(e.key.toLowerCase()==="e") $("#on").click();
  if(e.key.toLowerCase()==="r"&&!e.repeat){
    const options=all("#routes button");
    options[(options.findIndex(b=>b.textContent===route)+1)%options.length].click();
  }
  if(e.key.toLowerCase()==="p") setScene("Cover");
  if(e.key.toLowerCase()==="a"&&scene==="Constellation") $("#starArt").click();
  if(e.key.toLowerCase()==="c") setScene(scene==="Constellation"?"Aurora":"Constellation");
});

// Original eight-bar loop. Only create an audio context after unmute.
function tone(note,length,volume,wave="sine",end=0){
  const t=audio.currentTime,osc=audio.createOscillator(),env=audio.createGain();
  osc.type=wave;
  osc.frequency.value=440*2**((note-69)/12);
  if(end) osc.frequency.exponentialRampToValueAtTime(end,t+.12);
  env.gain.setValueAtTime(.0001,t);
  env.gain.exponentialRampToValueAtTime(volume,t+(end ? 0.006 :.03));
  env.gain.exponentialRampToValueAtTime(.0001,t+length);
  osc.connect(env).connect(master);osc.start(t);osc.stop(t+length);
}
function music(){
  if(!audio||audio.state!=="running"||!playing||document.hidden)return;
  const beat=Math.floor(time*4);
  if(beatIndex===beat)return;
  beatIndex=beat;
  const root=[45,41,48,43][Math.floor(beat/16)%4];
  const scale=[0,7,12,root===45?15:16,19];
  if(beat%4===0) tone(48,.34,.21,"sine",48);
  if(beat%8===0){
    tone(root-12,1.9,.14);
    for(const step of scale.slice(1,4)) tone(root+step,2,.052);
  }
  tone(root+scale[[2,1,3,1,4,2,3,1][beat%8]]+(beat%2?0:12),.82,beat%2 ? 0.023 :.048,"triangle");
}
$("#sound").onclick=async()=>{
  try{
    if(!audio){
      audio=new AudioContext();master=audio.createGain();master.connect(audio.destination);
    }else{
      await audio.close();audio=null;
    }
    if(audio){await audio.resume();if(!playing)toggle();}
    $("#sound").innerHTML=icon(audio?"sound":"mute");
    $("#sound").setAttribute("aria-label",$("#sound").title=audio?"Mute demo track":"Unmute demo track");
  }catch{alert("Audio playback isn’t available in this browser.");}
};
function syncPlayback(){
  $("#play").innerHTML=icon(playing?"pause":"play");
  $("#play").setAttribute("aria-label",playing?"Pause":"Play");
  if(playing&&!document.hidden){
    audio?.resume();
    if(media?.play) media.play().catch(()=>{});
  }else{
    audio?.suspend();media?.pause?.();
  }
  last=performance.now();
}
function toggle(){playing=!playing;syncPlayback();}
$("#play").onclick=toggle;
document.addEventListener("visibilitychange",syncPlayback);
function seek(t){
  time=(t+32)%32;
  beatIndex=-1;
  if(media?.duration)media.currentTime=time%media.duration;
  render();
}
$("#back").onclick=()=>seek(Math.floor(time/4)*4-4);
$("#forward").onclick=()=>seek(Math.floor(time/4)*4+4);
$("#seek").oninput=e=>seek(Math.min(31.99,+e.target.value));
const positions=[[.16,.41],[.31,.55],[.43,.34],[.54,.48],[.68,.35],[.82,.53],[.64,.59],[.46,.56],[.32,.38]];
const dust=Array.from({length:165},(_,i)=>[(i*.61803)%1,(i*i*.31765)%1,.4+(i%8)/12]);
const clamp=x=>Math.max(0,Math.min(1,x));
function rgb(hex){return [1,3,5].map(i=>parseInt(hex.slice(i,i+2),16));}
function sample(colors,t){
  const z=((t%1)+1)%1*colors.length,i=Math.floor(z)%colors.length;
  const a=rgb(colors[i]),b=rgb(colors[(i+1)%colors.length]);
  return a.map((c,k)=>Math.round(c+(b[k]-c)*(z-i)));
}
function pool(x,y,r,color,alpha){
  const gradient=ctx.createRadialGradient(x,y,0,x,y,r);
  gradient.addColorStop(0,color);gradient.addColorStop(1,color+"00");
  ctx.globalAlpha=alpha;ctx.fillStyle=gradient;ctx.fillRect(x-r,y-r,2*r,2*r);ctx.globalAlpha=1;
}
const preview=document.createElement("canvas");
preview.width=preview.height=18;
const cover=$("#cover");
function prepareArt(){
  preview.getContext("2d").drawImage(cover,0,0,18,18);
  render();
}
if(cover.complete&&cover.naturalWidth)preview.getContext("2d").drawImage(cover,0,0,18,18);
else cover.addEventListener("load",prepareArt);
function artwork(beat){
  const size=Math.max(w,h);
  ctx.globalAlpha=v.coverLight*(compact ? .011:.009);
  ctx.drawImage(compact?preview:cover,(w-size)/2,(h-size)/2,size,size);
  ctx.globalAlpha=1;
  if(!v.smoke)return;
  ctx.save();
  ctx.globalCompositeOperation="screen";
  for(let side=0;side<2;side++){
    const t=time*.56+side*4.3;
    const stream=new Path2D();
    for(let p=0;p<=80;p++){
      const u=p/80,f=u*7+t,curl=f+1.45*Math.sin(u*4+t*.49);
      const x=(side ? .78:.22)+(.076+beat*.015)*Math.sin(curl)+.03*Math.sin(f*2.3-t*.8);
      stream.lineTo(x*w,u*h);
    }
    ctx.strokeStyle=side?"#ffdab0":"#e9d6ff";
    for(let i=1;i<9;i++){
      ctx.globalAlpha=v.smoke*.0019/i;
      ctx.lineWidth=i*i*w*.00086;
      ctx.stroke(stream);
    }
  }
  ctx.restore();
}
function backdrop(colors,beat){
  ctx.globalCompositeOperation="source-over";
  ctx.clearRect(0,0,w,h);
  if(live){drawLive();return;}
  if(scene==="Local"){
    ctx.fillStyle="rgba(5,6,16,"+v.shade/100+")";ctx.fillRect(0,0,w,h);return;
  }
  ctx.fillStyle=scene==="Dark"?"#050509":"#090914";
  ctx.fillRect(0,0,w,h);
  if(scene==="Dark")return;
  const stars=scene==="Constellation";
  if(artActive()&&cover.complete&&cover.naturalWidth){
    artwork(beat);
    if(!stars)return;
  }
  const a=colors[0],b=colors[Math.floor(colors.length/2)];
  const x=.08+.075*Math.sin(time*.6),y=.44+.11*Math.cos(time*.72);
  pool(w*x,h*y,w*.59,a,stars ? 0.085 :.22+beat*.06);
  pool(w*(1-x),h*(1-y),w*.6,b,stars ? 0.075 :.23+beat*.07);
  ctx.fillStyle="#ffffff";
  for(const [dx,dy,r] of dust){
    ctx.globalAlpha=.14+.4*r;ctx.fillRect(dx*w,dy*h,r*1.5,r*1.5);
  }
  ctx.globalAlpha=1;
  if(stars)return;
  const ink=ctx.createLinearGradient(0,0,w,0);
  colors.forEach((c,i)=>ink.addColorStop(i/(colors.length-1),c));
  ctx.strokeStyle=ink;
  ctx.globalCompositeOperation="lighter";
  if(scene==="Pulse"){
    const n=Math.round(w/10);
    ctx.lineWidth=w/n*.52;ctx.lineCap="round";
    for(let i=0;i<n;i++){
      const u=(i+.5)/n;
      const a=Math.pow(Math.abs(Math.sin(i*.61-time*2)*Math.cos(i*.21+time)),.7);
      const size=h*(.02+(.18+.09*beat)*a)*(.24+.76*Math.abs(2*u-1));
      ctx.globalAlpha=.25+.48*Math.abs(2*u-1);
      ctx.beginPath();ctx.moveTo(u*w,h*.5-size);ctx.lineTo(u*w,h*.5+size);ctx.stroke();
    }
    ctx.lineCap="butt";
  }else{
    // Two moving fans of fine threads around the lyric focus.
    for(let j=0;j<52;j++){
      const u=j/51,t=time*.65;
      const bend=.13*Math.cos(t+u*2.3),lift=.03*beat;
      ctx.globalAlpha=.11+.16*(.5+.5*Math.sin(u*12+t));
      ctx.lineWidth=j%9===0?1.6:.8;
      ctx.beginPath();ctx.moveTo(-w*.05,h*(.42+bend));
      ctx.bezierCurveTo(w*.16,h*(.95-u*.76+lift),w*.19,h*(.07+u*.34+bend),w*.32,h*(.24+.05*u+bend*.3));
      ctx.bezierCurveTo(w*.49,h*(.40+.56*u),w*.54,h*(.10+.36*u),w*.7,h*(.69+.09*u+bend*.5));
      ctx.bezierCurveTo(w*.82,h*(.88-u*.48),w*.83,h*(.18+u*.64-lift),w*1.07,h*(.4-bend));
      ctx.stroke();
    }
  }
  ctx.globalAlpha=1;ctx.globalCompositeOperation="source-over";
}
function constellation(colors,beat){
  const word=Math.floor(time),shift=$("#shift").checked?time*v.shiftSpeed*.00038+word*.084+beat*.043:0;
  const single=lines.flatMap(l=>l.split(" "));
  const offset=lines.slice(0,Math.floor(time/4)).reduce((n,l)=>n+l.split(" ").length,0);
  const n=offset+Math.floor(time%4/4*lines[Math.floor(time/4)].split(" ").length);
  const short=w<520;
  const progress=time%4/4*lines[Math.floor(time/4)].split(" ").length;
  const mix=lessMotion.matches?1:1-(1-clamp((progress%1)*3.8))**3;
  const end=positions[n%positions.length],from=positions[(n+positions.length-1)%positions.length];
  const tip=end.map((p,k)=>from[k]+(p-from[k])*mix);
  if(artActive())pool(tip[0]*w,tip[1]*h,w*.38,"#080721",.53);
  ctx.textAlign="center";ctx.lineWidth=1.4;
  for(let i=v.count-1;i>=0;i--){
    const idx=(n+positions.length-i)%positions.length;
    const [x,y]=(i?positions[idx]:tip).map((p,k)=>p*(k?h:w));
    const c="rgb("+sample(colors,shift+i/7)+")";
    ctx.fillStyle=ctx.strokeStyle=c;
    ctx.globalAlpha=1-i*.09;
    if(i){
      const next=i===1?tip:positions[(idx+1)%positions.length];
      ctx.beginPath();ctx.moveTo(x,y);ctx.lineTo(next[0]*w,next[1]*h);ctx.stroke();
    }else{
      ctx.beginPath();ctx.arc(x,y,short?14:21,0,2*Math.PI);ctx.stroke();
      ctx.shadowBlur=v.halo*.35;ctx.shadowColor=c;
    }
    ctx.font=(i?14:short?29:46)+"px Georgia";
    ctx.fillText("✦",x,y+(i?5:short?10:15));
    ctx.font="600 "+(i?(short?10:14):Math.min(42,w*.067))+"px Segoe UI, sans-serif";
    if(!i)ctx.fillStyle="white";
    ctx.fillText(single[(n-i+single.length)%single.length],x,y+(i?20:short?41:60),w*.29);
    ctx.shadowBlur=0;
  }
  ctx.globalAlpha=1;
}

// Screen sync reads only the simulation, downsampled once per frame.
const grid=document.createElement("canvas");
grid.width=96;grid.height=60;
const tiny=grid.getContext("2d",{willReadFrequently:true});
function picture(){
  tiny.clearRect(0,0,96,60);
  if(live){
    if(view)tiny.drawImage(canvas,view.x*canvas.width/w,view.y*canvas.height/h,view.w*canvas.width/w,view.h*canvas.height/h,0,0,96,60);
    return tiny.getImageData(0,0,96,60).data;
  }
  if(media){
    const width=media.videoWidth||media.naturalWidth,height=media.videoHeight||media.naturalHeight;
    if(width&&height){
      const k=Math.max(w/width,h/height),dw=width*k/w*96,dh=height*k/h*60;
      tiny.drawImage(media,(96-dw)/2,(60-dh)/2,dw,dh);
    }
  }
  tiny.drawImage(canvas,0,0,96,60);
  return tiny.getImageData(0,0,96,60).data;
}
function zone(pixels,side,i){
  const across=side%2===0,layers=Math.floor((across?60:96)*v.reach/100);
  let red=0,green=0,blue=0,sum=0;
  for(let d=0;d<layers;d++)for(let j=0;j<(across?8:5);j++){
    const x=across?i*8+j:side===1?95-d:d;
    const y=across?(side===0?d:59-d):i*5+j;
    const k=(y*96+x)*4,r=pixels[k],g=pixels[k+1],b=pixels[k+2];
    const high=Math.max(r,g,b),weight=high*(1+(high-Math.min(r,g,b))/20)*(layers-.75*d);
    red+=r*weight;green+=g*weight;blue+=b*weight;sum+=weight;
  }
  const top=Math.max(red,green,blue);
  return [red,green,blue].map(c=>Math.round(255*clamp((c-(top-c)*v.boost*.006)*(1+v.boost*.009)/(sum||1)/255)));
}
// Interpolate a small strip texture, keeping the gradient continuous between zones.
const strip=document.createElement("canvas");
strip.width=144;strip.height=48;
const ink=strip.getContext("2d");
const texture=ink.createImageData(strip.width,strip.height);
function ribbon(colors,beat,reverse){
  const drift=Math.sin(travel*2*Math.PI),y=h*(.55+.11*drift);
  const line=new Path2D();
  line.moveTo(0,h*.72);
  line.bezierCurveTo(.18*w,h*(.73-.22*drift),.22*w,h*(.09+.15*drift),.5*w,y);
  line.bezierCurveTo(.78*w,2*y-h*(.09+.15*drift),.84*w,h*(.21+.22*drift),w,h*.36);
  const hot=sample(colors,travel),len=w*v.width*.015*(reverse?-1:1);
  glow.save();
  for(const turn of [0,reverse?-1:1]){
    const x=(travel+turn)*w;
    const stroke=glow.createLinearGradient(x-len,0,x,0);
    stroke.addColorStop(0,"transparent");
    stroke.addColorStop(.56,"rgba("+hot+",.54)");
    stroke.addColorStop(.85,"rgb("+hot+")");
    stroke.addColorStop(.94,"#fff");
    stroke.addColorStop(1,"transparent");
    glow.strokeStyle=stroke;
    for(let i=0;i<5;i++){
      glow.lineWidth=i===4?1.8+beat+v.rim*.46:(12+v.spread)*.72*.44**i;
      glow.globalAlpha=clamp([.04,.07,.13,.27,1][i]*v.gain*v.brightness*.000156);
      glow.stroke(line);
    }
  }
  glow.restore();
}
function light(colors,beat){
  glow.clearRect(0,0,w,h);
  if(!$("#on").checked||!v.brightness)return;
  const pixels=mode==="Screen sync"?picture():null;
  const energy=mode==="Music sync"?1+v.reaction*.01*(beat-.38):1;
  const shift=mode==="Static"?0:phase;
  const total=2*(w+h),start=[0,w,w+h,2*w+h];
  const sweep=sweeping()&&route!=="Ribbon",running=$("#runner").checked,reverse=$("#reverse").checked;
  if(sweeping()&&route!=="Rim")ribbon(colors,beat,reverse);
  for(let side=0;side<4;side++){
    if(!sides[side])continue;
    const length=side%2?h:w;
    const zones=pixels?Array.from({length:12},(_,i)=>zone(pixels,side,side<2?i:11-i)):null;
    glow.save();
    if(side===1){glow.translate(w,0);glow.rotate(Math.PI/2);}
    if(side===2){glow.translate(w,h);glow.rotate(Math.PI);}
    if(side===3){glow.translate(0,h);glow.rotate(-Math.PI/2);}
    const maxDepth=v.spread*(pixels?1.55:1)+v.rim;
    for(let i=0;i<strip.width;i++){
      const t=(i+.5)/strip.width,u=(start[side]+t*length)/total;
      const z=Math.max(0,Math.min(11,t*12-.5)),k=Math.floor(z);
      const color=zones?zones[k].map((c,j)=>c+(zones[Math.min(11,k+1)][j]-c)*(z-k)):sample(colors,u*v.repeat+shift);
      const power=clamp(Math.max(...color)/220);
      const d=((reverse?u-travel:travel-u)+1)%1;
      const trail=d/(v.width*.015);
      const sweepLight=sweep&&trail<1?Math.min(1,trail*14)*(1-trail)*v.gain*.014:0;
      const spark=sweepLight+(running?clamp(d*12/(v.width*.01))*clamp(1-d/(v.width*.01))**2*v.gain*.01*(.34+.66*beat):0);
      const opacity=clamp(v.brightness*.01*(energy*(sweep ? .33:pixels?1-v.intensity*.01*(1-power):1)+spark));
      const depth=v.spread*(pixels?1+v.depth*.01*(power*1.25-.7):1);
      for(let j=0;j<strip.height;j++){
        const p=(j*strip.width+i)*4;
        const distance=clamp((j*maxDepth/(strip.height-1)-v.rim)/depth);
        texture.data[p]=color[0]+spark*320;
        texture.data[p+1]=color[1]+spark*320;
        texture.data[p+2]=color[2]+spark*320;
        texture.data[p+3]=255*opacity*(1-distance)**(4.7-v.soft*.034);
      }
    }
    ink.putImageData(texture,0,0);
    glow.drawImage(strip,0,0,length,maxDepth);
    glow.restore();
  }
}
const help={
  "Screen sync":"Screen sync samples the colors in this scene. Adjust reach and color boost in Effects.",
  "Music sync":"Music sync follows the beat. Turn on sound to hear the demo track.",
  Drift:"Drift moves the palette around the edges. Change its speed or direction in Effects.",
  Static:"Static keeps the edge colors in place. Choose a palette or mix your own."
};
function text(selector,value){
  const el=$(selector);
  if(el.textContent!==value)el.textContent=value;
}
const formatter=new Intl.DateTimeFormat("en-GB",{weekday:"short",day:"numeric",month:"short"});
let lastLine="",lastMinute=-1;
function render(){
  if(!w)return;
  const beat=Math.exp(-((time%.5)*6)),stars=scene==="Constellation";
  let colors=palettes[palette];
  if(stars)colors=theme==="Gold"?["#fff2b9","#df9652"]:theme==="Album art"?palettes["Album art"]:theme==="Spectrum"?palettes.Spectrum:colors;
  backdrop(colors,beat);
  if(live){
    if(live.detect&&!region)glow.clearRect(0,0,w,h);
    else light(colors,Math.exp(-(performance.now()%500)*.006));
    text("#info","Screen sync follows your selection. Capture stays local to this browser.");
    return;
  }
  if(stars)constellation(colors,beat);
  light(artActive()?palettes["Album art"]:colors,beat);
  const i=Math.floor(time/4),words=lines[i].split(" "),active=Math.floor(time%4/4*words.length);
  const key=[i,active,style,album,stars,compact,artActive()].join("|");
  if(key!==lastLine){
    lastLine=key;
    stage.classList.toggle("album",album&&!stars&&style!=="Clock");
    stage.classList.toggle("compact",compact&&!stars);
    $("#artToggle").hidden=stars?!artActive():!compact;
    $("#artToggle").setAttribute("aria-label",stars?"Return to compact player":"Expand cover to Constellation");
    $("#center").hidden=compact||stars||style==="Clock";
    $("#layout").innerHTML=compact&&!stars?icon("film")+"Compact":album&&!stars?icon("film")+"Album":icon("moon")+"Night";
    text("#previous",lines[(i+7)%8]);text("#next",lines[(i+1)%8]);
    $("#line").innerHTML=words.map((word,n)=>n===active&&style==="Word sync"?"<em>"+word+"</em>":word).join(" ");
  }
  stage.style.setProperty("--focus",colors[0]);
  const now=Math.floor(Date.now()/60000);
  if(lastMinute!==now){
    lastMinute=now;
    const date=poster?new Date(2026,11,16,22,24):new Date();
    text("#date",formatter.format(date));
    text("time",date.toTimeString().slice(0,5));
  }
  text("#elapsed","0:"+String(Math.floor(time)).padStart(2,"0"));
  $("#seek").value=time;
  $("#seek").style.setProperty("--value",time/32*100+"%");
  text("#info",scene==="Local"?"This file stays on your device. Switch scenes to release it.":stars?
    "Choose a theme, cover brightness and smoke in Player.":compact?"Select the cover to open Constellation.":!$("#on").checked?
    "Edge lighting is off. The player keeps going independently.":help[mode]);
}
function resize(){
  w=stage.clientWidth;h=stage.clientHeight;
  const ratio=Math.min(devicePixelRatio,1.6,1800/w);
  for(const layer of [canvas,edge]){
    layer.width=Math.round(w*ratio);layer.height=Math.round(h*ratio);
    layer.getContext("2d").setTransform(ratio,0,0,ratio,0,0);
  }
  render();
}
function frame(now){
  if(live&&!document.hidden&&now-last>=48){
    last=now;render();
  }else if(playing&&!document.hidden&&now-last>=1000/31){
    const dt=(now-last)/1000;last=now;
    time=(time+dt)%32;
    const dir=$("#reverse").checked?-1:1;
    if(mode!=="Static")phase=(phase+dt*dir*v.drift*(mode==="Drift" ? 0.0018 :.0011)+1)%1;
    travel=(travel+dt*dir*(sweeping() ? (.043+v.speed*.002)*(1+.84*Math.exp(-((time%.5)*6))):.14+v.speed*.009)+1)%1;
    music();render();
  }
  requestAnimationFrame(frame);
}
setPalette(palette);setMode(mode);setScene(scene);
syncPlayback();resize();
new ResizeObserver(resize).observe(stage);
requestAnimationFrame(frame);
