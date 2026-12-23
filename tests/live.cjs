const vm = require("node:vm");
const fs = require("node:fs");
const assert = require("node:assert/strict");
const source = fs.readFileSync(require.resolve("../extension/live.js"),"utf8");
const button = name => ({dataset:{},closest:()=>null,getAttribute:()=>name,isConnected:true});
for (const hostname of ["app.baze.co","chatgpt.com"]) {
  const messages = [], old = button("좋아요"), fresh = button("좋아요");
  let nodes = [old], inspect, mutate, now = 30000;
  const context = {
    Date:{now:()=>now},setTimeout(){},clearTimeout(){},
    location:{hostname,pathname:"/c/test"},
    document:{hidden:true,title:"작업 테스트",querySelector:()=>null,querySelectorAll:()=>nodes},
    chrome:{runtime:{id:"test",sendMessage:async e=>messages.push(e)}},
    queueMicrotask:fn=>fn(), MutationObserver:class {constructor(fn){mutate=fn} observe(){}}, crypto:require("node:crypto"),
    setInterval:fn=>{inspect=fn}
  };
  vm.runInNewContext(source,context);
  assert.equal(messages.length,0);
  nodes = [old,button("생성 중지")]; inspect();
  nodes = [old]; inspect();
  assert.equal(messages.length,1);
  nodes = [old,fresh]; mutate(); now+=2500; mutate();
  assert.deepEqual(messages.map(x=>x.state),["작업 중","완료"]);
  assert.equal(messages[0].turn,messages[1].turn);
  now+=3200; nodes = [old,fresh,button("Stop generating")]; inspect();
  nodes = [old,fresh,button("Continue generating")]; inspect();
  assert.equal(messages.at(-1).state,"중단");
  nodes = [old,fresh,button("답변 제출")]; inspect();
  assert.equal(messages.at(-1).state,"답변 필요");
  now+=3200; nodes = [old,fresh,button("Stop generating")]; inspect();
  assert.equal(messages.at(-1).state,"작업 중");
  nodes = [old,fresh,button("Retry response")]; inspect();
  assert.equal(messages.at(-1).state,"오류");
  now+=3200; nodes = [old,fresh,button("Stop generating")]; inspect();
  nodes = [old,fresh,button("좋아요")];
  context.document.querySelectorAll = s=>s.startsWith("[data-message") ? [{textContent:"테스트 질문?"}] : nodes;
  inspect(); now+=2500; inspect();
  assert.equal(messages.at(-1).state,"답변 필요");
  assert.ok(!JSON.stringify(messages).includes("테스트 질문"));
  if (hostname === "app.baze.co") {
    const handlers = {};
    let poll;
    nodes = [old];
    context.document.querySelectorAll = sel=>sel.startsWith("[data-message") ? [] : nodes;
    context.document.addEventListener=(k,f)=>{handlers[k]=f};
    context.chrome.runtime.onMessage={addListener:f=>{poll=f}};
    vm.runInNewContext(source,context);
    handlers.submit({target:{closest:()=>null}});
    const vote = {...button(""),querySelector:s=>s.includes("thumbs-up") ? {} : null};
    nodes = [old,vote];
    poll({type:"checktoken-scan"},null,()=>{});
    now+=2500; poll({type:"checktoken-scan"},null,()=>{});
    assert.deepEqual([messages.at(-1).state,messages.at(-1).hidden],["완료",true]);
    const size=messages.length;
    poll({type:"checktoken-scan"},null,()=>{});
    assert.equal(messages.length,size);
  }
  console.log("PASS tab events "+hostname);
}
