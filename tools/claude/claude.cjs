const {Terminal}=require('@xterm/headless'),pty=require('@lydell/node-pty'),path=require('path');
const exe=path.join(__dirname,'node_modules/@anthropic-ai/claude-code/bin/claude.exe');
function parse(screen){
 let result={};
 for(const [key,re] of [['primary',/current session/i],['secondary',/current week\s*\(all models\)/i]]){
  const i=screen.search(re);if(i<0)continue;
  const section=screen.slice(i+10,i+380).split(/current week|extra usage|current session/i)[0];
  const m=section.match(/(\d{1,3}(?:\.\d+)?)\s*%\s*(used|remaining|left)/i);
  if(m&&+m[1]<=100)result[key]={usedPercent:/used/i.test(m[2])?+m[1]:100-Number(m[1]),hint:(section.match(/Resets[^\n]{1,75}/i)||[''])[0].trim()};
 }
 return result;
}
if(process.argv[2]==='test'){
 const assert=require('assert');
 const r=parse('Current session\n ██  18% used\nResets 5pm\nCurrent week (all models)\n 65% used\nCurrent week (Sonnet only)\n 90% used');
 assert.equal(r.primary.usedPercent,18);assert.equal(r.secondary.usedPercent,65);
 assert.deepEqual(parse('Current session\nCurrent week (Sonnet only)\n 90% used'),{});
 console.log('Claude parser OK');process.exit();
}
const t=new Terminal({cols:132,rows:48,allowProposedApi:true});
const p=pty.spawn(exe,[],{cols:132,rows:48,cwd:__dirname,env:{...process.env,DISABLE_AUTOUPDATER:'1',LANG:'en_US.UTF-8'}});
let sent=false,done=false;
function finish(obj){if(done)return;done=true;try{p.kill()}catch{}process.stdout.write(JSON.stringify(obj),()=>process.exit())}
p.onData(s=>t.write(s));p.onExit(()=>finish({}));
setInterval(()=>{
 const b=t.buffer.active;
 const screen=Array.from({length:t.rows},(_,i)=>b.getLine(b.viewportY+i)?.translateToString(true)||'').join('\n');
 if(!sent&&/^\s*❯/m.test(screen)&&/for shortcuts|bypass permissions|shift\+tab|Try "/i.test(screen)&&!/trust this folder|safety check|select a login|choose the text style/i.test(screen)){
 sent=true;p.write('/usage');setTimeout(()=>{if(!done)p.write('\r')},350);
 }
 if(sent){const r=parse(screen);if(r.primary&&r.secondary)finish(r)}
},300);
setTimeout(()=>{const b=t.buffer.active;finish(sent?parse(Array.from({length:t.rows},(_,i)=>b.getLine(b.viewportY+i)?.translateToString(true)||'').join('\n')):{})},22000);
