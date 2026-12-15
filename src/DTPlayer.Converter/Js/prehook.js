// DTPlayer 사전 훅 — three.js 바로 뒤에 끼워 넣음. 만들어지는 THREE.Scene 을 모두 기록 (탭 정보가 없을 때 쓰는 대비책).
(function () {
  if (typeof THREE === "undefined" || !THREE.Scene) return;
  const Base = THREE.Scene, list = window.__DT_SCENES__ = [];
  class DtScene extends Base { constructor() { super(); list.push(this); } }
  try { THREE.Scene = DtScene; } catch (e) { /* 읽기 전용이면 대비책 없이 */ }
})();
