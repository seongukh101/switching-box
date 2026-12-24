(() => {
  const q = id => document.getElementById(id);
  const select = q("sbLanguage");
  const note = q("sbLanguageNote");
  const en = document.documentElement.lang === "en";
  const params = new URLSearchParams(location.search);
  const allowed = ["auto","ko","en"];
  let saved=allowed.includes(params.get("langPref")) ? params.get("langPref") : "auto";
  select.value=saved;
  const post = message => window.chrome?.webview?.postMessage(JSON.stringify(message));
  select.addEventListener("change", event => {
    if(!event.isTrusted || !allowed.includes(select.value)) return;
    if(window.chrome?.webview){
      select.disabled=true;
      post({cmd:"language-change",language:select.value});
    }else{
      note.textContent=en?"Language selection is available in the desktop app.":"언어 선택은 데스크톱 앱에서 적용할 수 있어요.";
      select.value=saved;
    }
  });
  window.chrome?.webview?.addEventListener("message",event=>{
    const r=event.data?.languageSetting;
    if(!r)return;
    select.disabled=false;
    if(r.ok&&allowed.includes(r.preference))saved=r.preference;
    select.value=saved;
    note.textContent=r.ok?(en?"Saved. Fully exit and reopen Switching Box to apply.":"저장했어요. 스위칭 박스를 완전히 종료했다가 다시 열면 적용돼요."):(en?"Could not save the language preference.":"언어 설정을 저장하지 못했어요.");
  });
})();