(() => {
  const baze = location.hostname === "app.baze.co";
  function pageTitle() {
    return document.title.replace(/^(ChatGPT|BAZE)\s*[-–—|·:]\s*/i,"")
      .replace(/\s*[-–—|·]\s*(ChatGPT|BAZE).*$/i,"").trim().slice(0,160);
  }
  const menu = /^(API\s*키|API\s*keys?|마이\s*페이지|My\s*Page|API Gateway|설정|Settings)$/i;
  let path, baseline, active, queued, lastSent = 0;
  let intent, previousButton, lastPulse = 0, finishedAt = -Infinity, confirmTimer;
  function pulse() {
    lastPulse = Date.now();
    chrome.runtime.sendMessage({state:"connected", hidden:document.hidden}).catch(() => {});
  }
  function rememberSend() {
    if (baseline === undefined) return;
    const now = Date.now();
    if (intent && now - intent.time < 700) return; // keydown/click and submit are one send
    intent = {time:now, count:baseline, last:previousButton};
    active = {turn:crypto.randomUUID(), count:baseline, last:previousButton, started:now};
    report("작업 중");
  }
  function markSent(event) {
    if (menu.test(pageTitle())) return;
    const el = event.target;
    if (el.closest?.('nav,aside,[hidden]')) return;
    if (event.type === "keydown") {
      if (event.key !== "Enter" || event.shiftKey || event.isComposing ||
          !el.closest?.('textarea,[contenteditable="true"],[role="textbox"]')) return;
    } else if (event.type === "click") {
      const btn = el.closest?.('button,[role="button"]');
      if (!btn || btn.disabled || btn.getAttribute("aria-disabled") === "true" || (!btn.matches('button[type="submit"]') &&
          !/^(전송|보내기|메시지 보내기|질문 보내기|send|send message)$/i.test(btn.getAttribute("aria-label") || btn.title || "") &&
          !btn.querySelector('svg.lucide-arrow-up,svg.lucide-send,svg.lucide-arrow-up-circle'))) return;
    }
    if (event.type !== "submit") {
      const editor = event.type === "keydown" ? el :
        el.closest?.("form")?.querySelector('textarea,[contenteditable="true"],[role="textbox"]');
      if (editor && !(editor.value ?? editor.textContent ?? "").trim() &&
          !editor.closest?.("form")?.querySelector('input[type="file"]')) return;
    }
    rememberSend();
  }
  const stop = /^(?:(?:응답|생성|답변|작업|실행|출력|메시지)(?: 생성)?\s*)?(?:중지|중단|정지|멈추기|중지하기|stop(?: generating| streaming| responding)?)$/i;
  const positive = /^(좋아요|like|good response|좋은 응답|좋은 답변|유용한 답변|응답이 좋습니다|피드백|feedback|give feedback)$/i;
  function report(state, finalQuestion = false) {
    const title = pageTitle();
    lastSent = Date.now();
    active.state = state;
    chrome.runtime.sendMessage({path, title, state, finalQuestion, hidden:document.hidden,
      focused:document.hasFocus?.(), turn:active.turn}).catch(() => {});
  }
  function inspect() {
    if (!chrome.runtime.id) return;
    if (baze && menu.test(pageTitle())) {
      active = intent = baseline = previousButton = undefined;
      return;
    }
    const next = location.pathname;
    if (path !== next) {
      path = next;
      // A new conversation may receive its permanent URL only after submission.
      if (!baze || !intent || intent.routed || Date.now() - intent.time > 15000) {
        active = intent = undefined;
      } else intent.routed = true;
      baseline = previousButton = undefined;
      finishedAt = -Infinity;
    }
    if (!baze && !/^\/(?:g\/[^/]+\/)?c\/[\w-]+\/?$/.test(path)) return;
    const scope = baze ? document : (document.querySelector("main") || document);

    if (intent && Date.now() - intent.time > 120000) intent = undefined;
    let busy = false, failure = "", question = "", count = 0, last;
    for (const el of scope.querySelectorAll('button,[role="button"]')) {
      if (el.closest('nav,aside,[aria-hidden="true"],[hidden]')) continue;
      const id = el.dataset.testid;
      const name = (el.getAttribute("aria-label") || el.title || el.getAttribute("data-tooltip") ||
        el.querySelector?.("svg title")?.textContent || el.textContent || "").trim();
      const icon = sel => baze && el.querySelector?.(sel);
      if (baze && (icon('svg.lucide-circle-stop,svg.lucide-stop-circle,svg[data-icon="stop"]') ||
          (icon("svg.lucide-square") && el.closest("form,[data-composer]")) ||
          /^(생성|답변|응답|작업|실행|출력)( 생성)?\s*(중지|중단|정지|멈추기)(하기)?$/i.test(name))) busy = true;
      if (/^(답변 제출|선택 제출|답변 보내기|submit answers?|submit choices?)$/i.test(name)) question = "답변 필요";
      if (/^(승인|승인하기|한 번 허용|실행 허용|allow once|approve|approve once)$/i.test(name)) question = "승인 필요";
      if (id === "stop-button" || stop.test(name)) busy = true;
      if (id === "good-response-turn-action-button" || positive.test(name) ||
          icon('svg.lucide-thumbs-up,svg[data-icon="thumbs-up"]')) {
        count++;
        last = el;
        failure = "";
      }
      if (/^(계속 생성하기|생성 계속하기|continue generating)$/i.test(name)) failure = "중단";
      if (/^(응답 다시 시도|오류로 다시 시도|retry response|생성 다시 시도|retry generation)$/i.test(name)) failure = "오류";
    }
    const now = Date.now();
    if (baze && !active && busy && now - finishedAt < 3000) return;
    if (active && (busy || question)) active.candidate = null;
    if (question) {
      if (!active) active = {turn:crypto.randomUUID(), started:now, count:intent?.count ?? baseline ?? count, last:intent?.last ?? last};
      if (active.state !== question || Date.now() - lastSent > 2000) report(question);
    } else if (busy) {
      if (!active) {
        active = {turn:crypto.randomUUID(), started:now, count:intent?.count ?? baseline ?? count, last:intent?.last ?? last};
        report("작업 중");
      } else if (active.state !== "작업 중" || Date.now() - lastSent > 2000) report("작업 중");
    } else if (active) {
      const fresh = count > active.count ||
        (!baze && count > 0 && last !== active.last && !active.last?.isConnected);
      if (baze && !failure) {
        if (!fresh) {
          active.candidate = null;
          if (active.state === "작업 중" && now - lastSent > 2000 && now - active.started < 120000)
            report("작업 중");
          return;
        }
        // A React remount or a brief gap in the Stop button is not a completed turn.
        // Require stable feedback and no stop signal across consecutive observations.
        if (!active.candidate || active.candidate.count !== count) {
          active.candidate = {count, since:now};
          clearTimeout(confirmTimer);
          confirmTimer = setTimeout(inspect, Math.max(1650, 2400 - (now - active.started)));
          return;
        }
        if (now - active.candidate.since < 1600 || now - active.started < 2350) return;
      }
      if (failure || fresh) {
        // Inspect only the ending of the latest labeled assistant response locally.
        const replies = scope.querySelectorAll('[data-message-author-role="assistant"],[data-role="assistant"]');
        const end = replies[replies.length - 1]?.textContent?.trimEnd().slice(-16) || "";
        const asks = !failure && /[?？][\s*_~]*$/.test(end);
        report(failure || (asks ? "답변 필요" : "완료"), asks);
        if (baze && !failure) finishedAt = now;
        active = intent = undefined;
      }
    }
    if (!active) {
      baseline = count;
      previousButton = last;
    }
  }
  const observer = new MutationObserver(() => {
    if (!chrome.runtime.id) return;
    if (queued && !document.hidden) return;
    queued = true;
    // Background timers can be suspended for minutes. Inspect DOM changes
    // in the same task when hidden, including the final response controls.
    const check = () => { queued = false; inspect(); };
    if (document.hidden) queueMicrotask(check);
    else setTimeout(check, 120);
  });
  observer.observe(document.documentElement, {subtree:true, childList:true, attributes:true,
    attributeFilter:["aria-label","data-testid","hidden","title","aria-hidden","disabled","data-state"]});
  if (document.addEventListener) {
    document.addEventListener("visibilitychange", () => {
      queued = false;
      inspect();
    });
    if (baze) {
      for (const type of ["click","keydown","submit"]) document.addEventListener(type, markSent, true);
      chrome.runtime.onMessage.addListener((msg, sender, reply) => {
        if (msg?.type !== "checktoken-scan") return;
        inspect();
        reply({running:!!active, hidden:document.hidden});
      });
    }
    pulse();
  }
  setInterval(() => {
    if (!chrome.runtime.id) return;
    if (baze && document.addEventListener && Date.now() - lastPulse > 15000) pulse();
    inspect();
  }, 2500);
  inspect();
})();
