let host;
const latest = new Map();
let retry;
// A native messaging connection keeps this worker independent of page timers.
const bazeTabs = new Set();
const scanning = new Set();
chrome.tabs.onRemoved.addListener(id => { bazeTabs.delete(id); latest.delete(id); heartbeat.delete(id); });
setInterval(async () => {
  for (const id of bazeTabs) {
    if (scanning.has(id)) continue;
    scanning.add(id);
    chrome.tabs.sendMessage(id, {type:"checktoken-scan"}, {frameId:0}).then(reply => {
      if (!reply) return;
      const now = Date.now();
      if (host && now - (heartbeat.get(id) || 0) >= 10000) {
        host.postMessage({service:"baze",state:"connected",hidden:reply.hidden});
        heartbeat.set(id, now);
      }
    }).catch(() => { bazeTabs.delete(id); heartbeat.delete(id); }).finally(() => scanning.delete(id));
  }
}, 1500);
const heartbeat = new Map();
function send(tabId) {
  if (!latest.size) return;
  if (!host) {
    const port = chrome.runtime.connectNative("com.checktoken.live");
    host = port;
    port.onDisconnect.addListener(() => {
      void chrome.runtime.lastError;
      host = null;
      clearTimeout(retry);
      retry = setTimeout(() => {
        for (const [id, item] of latest)
          if (Date.now() - item.time > 15000) latest.delete(id);
        send();
      }, 3000);
    });
  }
  if (tabId !== undefined) host.postMessage(latest.get(tabId).data);
  else for (const {data} of latest.values()) host.postMessage(data);
  setTimeout(() => {
    for (const [id, item] of latest)
      if (Date.now() - item.time >= 15000) latest.delete(id);
  }, 15500);
}
chrome.runtime.onMessage.addListener((data, sender) => {
  if (!sender.tab || sender.frameId !== 0) return;
  const url = new URL(sender.url);
  if (url.protocol !== "https:" ||
      !["app.baze.co", "chatgpt.com", "chat.openai.com"].includes(url.hostname)) return;
  data.service = url.hostname === "app.baze.co" ? "baze" : "gpt";
  if (data.service === "baze") bazeTabs.add(sender.tab.id);
  if (data.state === "connected" && latest.has(sender.tab.id)) {
    if (host) host.postMessage(data);
    return;
  }
  latest.set(sender.tab.id, {data, time:Date.now()});
  send(sender.tab.id);
});
