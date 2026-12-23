const assert = require("node:assert/strict");
const fs = require("node:fs");
const vm = require("node:vm");
let tick, incoming, remove;
const events = [], scans = [];
const port = {postMessage:m=>events.push(m),onDisconnect:{addListener(){}}};
const chrome = {
  runtime:{connectNative:()=>port,onMessage:{addListener:f=>incoming=f}},
  tabs:{
    onRemoved:{addListener:f=>remove=f},
    sendMessage:async(id,m)=>{
      assert.equal(m.type,"checktoken-scan");
      scans.push(id);
      return {hidden:true};
    }
  }
};
vm.runInNewContext(fs.readFileSync(require.resolve("../extension/worker.js"),"utf8"),
  {chrome,URL,setInterval:f=>{tick=f},setTimeout(){},clearTimeout(){}});
(async()=>{
  const tab = id=>({tab:{id},frameId:0,url:"https://app.baze.co/chat/"+id});
  incoming({state:"connected"},tab(1));
  incoming({state:"connected"},tab(2));
  incoming({state:"connected"},{...tab(3),url:"https://example.org/"});
  await tick();
  await new Promise(r=>setImmediate(r));
  assert.deepEqual(scans,[1,2]);
  assert.equal(events.filter(x=>x.service==="baze" && x.hidden).length,2);
  incoming({state:"완료",hidden:true},tab(2));
  assert.equal(events.at(-1).state,"완료");
  remove(2);
  await tick();
  assert.deepEqual(scans,[1,2,1]);
  console.log("PASS independent BAZE background polling, delivery and tab removal");
})().catch(e=>{console.error(e);process.exitCode=1});
