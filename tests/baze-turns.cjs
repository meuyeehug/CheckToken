const vm = require("node:vm");
const fs = require("node:fs");
const assert = require("node:assert/strict");
const src = fs.readFileSync(require.resolve("../extension/live.js"),"utf8");
function scenario(hidden) {
  const btn = n => ({dataset:{},closest:()=>null,getAttribute:()=>n,isConnected:true});
  const handlers={}, events=[], old=btn("좋아요"), fresh=btn("좋아요"), stop=btn("생성 중지");
  let clock=30000, poll, nodes=[old];
  const context = {
    location:{hostname:"app.baze.co",pathname:"/c/1"},
    document:{hidden,hasFocus:()=>!hidden,title:"대화",querySelectorAll:s=>s.startsWith("[data-message")?[]:nodes,
              addEventListener:(k,h)=>handlers[k]=h},
    chrome:{runtime:{id:"test",sendMessage:async e=>{if(e.state!=="connected")events.push(e)},
                     onMessage:{addListener:f=>poll=f}}},
    crypto:require("node:crypto"),Date:{now:()=>clock},MutationObserver:class{observe(){}},
    setInterval(){},setTimeout(){},clearTimeout(){}
  };
  vm.runInNewContext(src,context);
  const read=(after,...buttons)=>{
    clock+=after; nodes=buttons;poll({type:"checktoken-scan"},null,()=>{});
  };
  function submit(){handlers.submit({type:"submit",target:{closest:()=>null}})}
  submit();submit();
  read(150,old,fresh);
  read(200,old,stop);
  old.isConnected=false;
  const rebuilt=btn("좋아요");
  read(250,rebuilt);
  read(200,rebuilt,stop);
  read(3000,rebuilt,stop);
  read(100,rebuilt,fresh);
  read(300,rebuilt,stop,fresh);
  read(400,rebuilt,fresh);
  read(2200,rebuilt,fresh);
  read(100,rebuilt,fresh,stop);
  read(250,rebuilt,fresh);
  read(2500,rebuilt,fresh);
  const states=events.map(e=>e.state).filter((s,i,a)=>s!==a[i-1]);
  console.log(hidden?"hidden":"visible",states.join(" -> "));
  assert.deepEqual(states,["작업 중","완료"]);
  assert.equal(new Set(events.map(e=>e.turn)).size,1);
  assert.equal(events.filter(e=>e.state==="완료").length,1);
  assert.equal(events.find(e=>e.state==="완료").focused,!hidden);
  submit();read(150,rebuilt,fresh,stop);read(100,rebuilt,fresh,btn("좋아요"));
  read(3000,rebuilt,fresh,btn("좋아요"));
  assert.equal(events.filter(e=>e.state==="완료").length,2);
  assert.equal(new Set(events.map(e=>e.turn)).size,2);
}
scenario(true);scenario(false);
