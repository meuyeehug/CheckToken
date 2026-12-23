const net = require("node:net");
const path = require("node:path");
const cp = require("node:child_process");
const assert = require("node:assert/strict");
const crypto = require("node:crypto");
const {key} = require("../extension/manifest.json");
const id = crypto.createHash("sha256").update(Buffer.from(key,"base64")).digest("hex")
  .slice(0,32).replace(/./g, x=>String.fromCharCode(97+parseInt(x,16)));
const sid = cp.execFileSync("whoami.exe",["/user","/fo","csv","/nh"]).toString().match(/S-1-[\d-]+/)[0];
const msg = Buffer.from(JSON.stringify({title:"테스트",state:"완료",service:"gpt",path:"/c/test"}));
const frame = Buffer.alloc(msg.length+4);
frame.writeUInt32LE(msg.length);
msg.copy(frame,4);
const timer=setTimeout(()=>{throw Error("Relay timeout")},5000);
const server=net.createServer(stream=>{
  const chunks=[];
  stream.on("data",chunk=>chunks.push(chunk));
  stream.on("end",()=>{
    assert.deepEqual(Buffer.concat(chunks),frame);
    clearTimeout(timer);
    server.close();
    console.log("PASS Native messaging relay");
  });
});
server.listen("\\\\.\\pipe\\CheckToken.Live."+sid,()=>{
  const p=cp.spawn(path.resolve(__dirname,"../dist/CheckToken.exe"),["chrome-extension://"+id+"/"],{windowsHide:true});
  p.stdin.end(frame);
});
