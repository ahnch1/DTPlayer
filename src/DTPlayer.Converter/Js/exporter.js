// DTPlayer 내보내기 스크립트 — 변환기가 HTML 페이지 안에서 실행한다 (headless 브라우저, CDP Runtime.evaluate).
// three.js 장면 그래프를 그대로 훑어서 JSON 으로 만든다. 좌표 · 단위는 three 그대로 (오른손 · Y 위 · mm). Unity 변환은 C# 쪽에서.
//   탭: 페이지가 window.__DT__ = { TABS, U, USUB, asmU, asmS } 를 남기면 그것을 (변환기가 본문 스크립트에 끼워 넣음),
//       없으면 만들어진 THREE.Scene 전부 (window.__DT_SCENES__, 탭 이름 · 시점 · 라벨 없음)
//   재질 · 형상 · 텍스처는 같은 것끼리 하나로 묶어 번호로 가리킨다.
(function () {
  const G = window;
  const R = (v, k) => Math.round(v * k) / k;

  function run(opts) {
    const rate = opts && opts.rate !== undefined ? +opts.rate : 15;   // 공정 표본 (초당), 0 = 애니메이션 없음
    let collect = null;
    const out = { title: document.title, edition: G.AXCS_EDITION || null, tabs: [], nodes: [], geometries: [], materials: [], textures: [], warnings: [] };
    const geoIds = new Map(), geoKeys = new Map(), matIds = new Map(), matKeys = new Map(), texIds = new Map(), texKeys = new Map();

    function texture(t) {
      if (!t) return -1;
      if (texIds.has(t.uuid)) return texIds.get(t.uuid);
      let png = null, w = 0, h = 0;
      try {
        const img = t.image;
        if (img) {
          let cv = img;
          if (!(img instanceof HTMLCanvasElement)) { cv = document.createElement("canvas"); cv.width = img.width; cv.height = img.height; cv.getContext("2d").drawImage(img, 0, 0); }
          png = cv.toDataURL("image/png"); w = cv.width; h = cv.height;
        }
      } catch (e) { out.warnings.push("texture: " + e.message); }
      if (!png) { texIds.set(t.uuid, -1); return -1; }
      const key = png + "|" + t.flipY + "|" + t.repeat.x + "," + t.repeat.y + "|" + t.offset.x + "," + t.offset.y;
      if (texKeys.has(key)) { const id = texKeys.get(key); texIds.set(t.uuid, id); return id; }
      const id = out.textures.length;
      out.textures.push({ png, w, h, flipY: !!t.flipY, repeat: [t.repeat.x, t.repeat.y], offset: [t.offset.x, t.offset.y], wrapS: t.wrapS, wrapT: t.wrapT });
      texIds.set(t.uuid, id); texKeys.set(key, id); return id;
    }

    function material(m) {
      if (!m) return -1;
      if (matIds.has(m.uuid)) return matIds.get(m.uuid);
      const o = { type: m.type, color: m.color ? "#" + m.color.getHexString() : null, opacity: m.opacity, transparent: !!m.transparent,
        side: m.side, depthWrite: m.depthWrite !== false, depthTest: m.depthTest !== false, alphaTest: m.alphaTest || 0,
        vertexColors: !!m.vertexColors, visible: m.visible !== false };
      if (m.metalness !== undefined) o.metal = m.metalness;
      if (m.roughness !== undefined) o.rough = m.roughness;
      if (m.emissive && (m.emissive.r || m.emissive.g || m.emissive.b)) { o.emissive = "#" + m.emissive.getHexString(); o.ei = m.emissiveIntensity; }
      if (m.map) o.map = texture(m.map);
      if (m.clippingPlanes && m.clippingPlanes.length) o.clip = true;
      if (m.linewidth && m.linewidth !== 1) o.linewidth = m.linewidth;
      const key = JSON.stringify(o);   // 내용이 같은 재질 (매번 new 한 것) 은 하나로
      if (matKeys.has(key)) { const id = matKeys.get(key); matIds.set(m.uuid, id); return id; }
      const id = out.materials.length; out.materials.push(o); matIds.set(m.uuid, id); matKeys.set(key, id); return id;
    }

    function arr(a, k) { if (!a) return null; const r = new Array(a.count * a.itemSize); let n = 0;
      for (let i = 0; i < a.count; i++) for (let c = 0; c < a.itemSize; c++) r[n++] = R(c === 0 ? a.getX(i) : c === 1 ? a.getY(i) : c === 2 ? a.getZ(i) : a.getW(i), k);
      return r; }

    function geometry(g, lines) {
      if (!g || !g.attributes || !g.attributes.position) return -1;
      if (geoIds.has(g.uuid)) return geoIds.get(g.uuid);
      const a = g.attributes, pos = arr(a.position, 100);
      const o = { type: g.type, topo: lines ? "lines" : "tri", pos };
      if (!lines && a.normal) o.nrm = arr(a.normal, 10000);
      if (a.uv) o.uv = arr(a.uv, 10000);
      if (a.color) o.col = arr(a.color, 1000);
      if (g.index) o.idx = Array.from(g.index.array);
      if (g.groups && g.groups.length > 1) o.groups = g.groups.map(x => [x.start, x.count, x.materialIndex || 0]);
      const key = pos.length < 6000 ? JSON.stringify(o) : null;   // 같은 모양 (BoxGeometry 등을 따로 만든 것) 은 하나로
      if (key && geoKeys.has(key)) { const id = geoKeys.get(key); geoIds.set(g.uuid, id); return id; }
      const id = out.geometries.length; out.geometries.push(o); geoIds.set(g.uuid, id); if (key) geoKeys.set(key, id); return id;
    }

    function node(obj) {
      const id = out.nodes.length, n = { name: obj.name || "", type: obj.type };
      out.nodes.push(n);
      if (collect) collect.push([obj, id]);
      const p = obj.position, q = obj.quaternion, s = obj.scale;
      if (p.x || p.y || p.z) n.p = [R(p.x, 1000), R(p.y, 1000), R(p.z, 1000)];
      if (q.x || q.y || q.z || q.w !== 1) n.q = [R(q.x, 1e6), R(q.y, 1e6), R(q.z, 1e6), R(q.w, 1e6)];
      if (s.x !== 1 || s.y !== 1 || s.z !== 1) n.s = [R(s.x, 1e5), R(s.y, 1e5), R(s.z, 1e5)];
      if (!obj.visible) n.hidden = true;
      if (obj.renderOrder) n.ro = obj.renderOrder;
      if (obj.isMesh || obj.isLine || obj.isPoints) {
        const lines = !!obj.isLineSegments || !!obj.isLine;
        if (obj.isLine && !obj.isLineSegments) n.strip = true;
        n.geo = geometry(obj.geometry, lines);
        const ms = Array.isArray(obj.material) ? obj.material : [obj.material];
        n.mat = ms.map(material);
      } else if (obj.isLight) {
        n.light = { kind: obj.type, color: "#" + obj.color.getHexString(), intensity: obj.intensity };
        if (obj.groundColor) n.light.ground = "#" + obj.groundColor.getHexString();
      }
      const ud = obj.userData || {};
      if (ud.info) n.info = { name: String(ud.info.name || ""), src: String(ud.info.src || ""), note: String(ud.info.note || "") };
      if (ud.cut) n.cut = String(ud.cut);
      if (ud.fill) n.fill = String(ud.fill);
      const kids = obj.children.filter(c => !c.isCamera).map(node);
      if (kids.length) n.kids = kids;
      return id;
    }

    function labels(list) {
      return (list || []).filter(l => l && l.p).map(l => {
        const o = { p: l.p.map(v => R(+v || 0, 100)), t: String(l.t || "") };
        if (l.t2) o.t2 = String(l.t2); if (l.c) o.c = String(l.c); if (l.k) o.k = String(l.k);
        if (l.ess) o.ess = true; if (l.grp) o.grp = String(l.grp); if (l.key) o.key = String(l.key);
        return o;
      });
    }

    function steps(api) {
      if (!api || !api.SPEC || !api.SPEC.steps) return [];
      return api.SPEC.steps.map((s, i) => ({ no: String(s.no != null ? s.no : i + 1), name: String(s.name || ""), what: String(s.what || ""), where: String(s.where || ""),
        dur: (() => { try { return api.stepDur(s); } catch (e) { return 0; } })() }));
    }


    // ── 공정 애니메이션: 페이지 재생과 같은 순서로 setState(공정, 진행률) 을 표본 → 바뀐 노드만 기록 (C# 이 키프레임으로 줄임)
    //   값: [노드, px, py, pz, qx, qy, qz, qw, sx, sy, sz, 보임 0/1, [재질…]] (three 좌표, 노드 내보낼 때와 같은 반올림)
    function snap(obj) {
      const p = obj.position, q = obj.quaternion, s = obj.scale;
      const v = [R(p.x, 1000), R(p.y, 1000), R(p.z, 1000), R(q.x, 1e6), R(q.y, 1e6), R(q.z, 1e6), R(q.w, 1e6), R(s.x, 1e5), R(s.y, 1e5), R(s.z, 1e5), obj.visible ? 1 : 0];
      if (obj.isMesh || obj.isLine || obj.isPoints) v.push((Array.isArray(obj.material) ? obj.material : [obj.material]).map(material));
      else v.push(null);
      return v;
    }
    function same(a, b) {
      for (let i = 0; i < 11; i++) if (a[i] !== b[i]) return false;
      const x = a[11], y = b[11];
      if (x === y) return true;
      if (!x || !y || x.length !== y.length) return false;
      for (let i = 0; i < x.length; i++) if (x[i] !== y[i]) return false;
      return true;
    }
    function animate(api, objs, rate) {
      if (!api || !api.SPEC || !api.SPEC.steps || !api.SPEC.steps.length) return null;
      const cur = new Map(); objs.forEach(([o, id]) => cur.set(id, snap(o)));   // 내보낸 첫 상태 = setState(0, 0)
      const clips = []; let samples = 0, missing = 0;
      api.SPEC.steps.forEach((S, i) => {
        let dur = 0; try { dur = +api.stepDur(S) || 0; } catch (e) { }
        if (!(dur > 0)) dur = 10;
        const n = Math.max(2, Math.ceil(dur * rate)), frames = [];
        for (let s = 0; s <= n; s++) {
          const u = s / n;
          try { api.setState(i, u); } catch (e) { out.warnings.push(`공정 ${i} setState(${u.toFixed(3)}): ${e.message}`); break; }
          const ch = [];
          objs.forEach(([o, id]) => { const v = snap(o), old = cur.get(id); if (!same(v, old)) { cur.set(id, v); ch.push([id].concat(v)); } });
          frames.push({ t: R(u * dur, 1000), c: ch }); samples++;
        }
        clips.push({ dur, frames });
      });
      try { api.setState(0, 0); } catch (e) { }
      return { rate, samples, clips };
    }

    const DT = G.__DT__;
    if (DT && DT.TABS) {
      DT.TABS.forEach(T => {
        try {   // 페이지 루프와 같은 첫 상태 (공정 0 · 처음)
          if (T.api) T.api.setState(0, 0);
          else { (DT.asmU || []).forEach(u => u.setState(0, 0.45)); (DT.asmS || []).forEach(u => u.setState(0, 0)); }
        } catch (e) { out.warnings.push(T.key + " setState: " + e.message); }
        T.scene.updateMatrixWorld(true);
        const views = {}; Object.keys(T.views || {}).forEach(k => { const v = T.views[k]; if (v && v[0] && v[1]) views[k] = [v[0].map(Number), v[1].map(Number)]; });
        collect = [];
        const tab = { key: T.key, name: T.name, isSub: !!T.isSub, background: T.scene.background && T.scene.background.isColor ? "#" + T.scene.background.getHexString() : null,
          views, labels: labels(T.labels), steps: steps(T.api), root: node(T.scene) };
        const objs = collect; collect = null;
        if (rate > 0) { try { tab.anim = animate(T.api, objs, rate); } catch (e) { out.warnings.push(T.key + " 애니메이션: " + e.message); } }
        out.tabs.push(tab);
      });
    } else {
      out.warnings.push("페이지 탭 정보(__DT__) 없음 — 만들어진 씬 전부를 내보냄");
      (G.__DT_SCENES__ || []).forEach((sc, i) => out.tabs.push({ key: "scene" + i, name: "Scene " + (i + 1), views: {}, labels: [], steps: [],
        background: sc.background && sc.background.isColor ? "#" + sc.background.getHexString() : null, root: node(sc) }));
    }
    return JSON.stringify(out);
  }

  G.__dtExport = function (opts) {
    try { return run(opts); } catch (e) { return JSON.stringify({ error: String(e && e.stack || e) }); }
  };
})();
