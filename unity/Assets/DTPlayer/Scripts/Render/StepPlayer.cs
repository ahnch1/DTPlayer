#nullable enable
using System;
using System.Collections.Generic;
using DTPlayer.Core.Scene;
using UnityEngine;

namespace DTPlayer.App.Render
{
    /// <summary>
    /// 공정 재생 (HTML 의 스텝 플레이어와 같음): 공정 i 의 클립을 시각 t 로 적용. 재생 중이면 t += 경과 × 속도, 끝나면 다음 공정 (마지막 뒤 처음).
    /// 트랙 = 노드 하나의 위치 · 회전 · 크기 · 보임 · 재질 키. 계산은 Core.Keyframes 와 같은 규칙.
    /// </summary>
    public sealed class StepPlayer : MonoBehaviour
    {
        public static readonly float[] Speeds = { 0.25f, 0.5f, 1f, 2f, 4f, 8f, 16f, 32f };

        sealed class Bound
        {
            public DtTrack Track = null!;
            public GameObject? Go;
            public MeshRenderer? Renderer;
            public int LastMaterialKey = -1;
        }

        SceneBuilder? builder;
        DtTab? tab;
        readonly List<List<Bound>> clips = new List<List<Bound>>();
        readonly float[] v3 = new float[3], v4 = new float[4];

        public int Step { get; private set; }
        public float Time { get; private set; }
        public bool Playing { get; set; }
        public float Speed { get; set; } = 1f;
        public bool HasClips => tab != null && tab.Clips.Count > 0;
        public int StepCount => tab?.Clips.Count ?? 0;
        public float Duration => HasClips ? tab!.Clips[Step].Duration : 0f;

        public float StepDurationOf(int step) => HasClips ? tab!.Clips[((step % StepCount) + StepCount) % StepCount].Duration : 0f;

        /// <summary>공정이 바뀔 때 (자동 넘김 포함)</summary>
        public event Action<int>? StepChanged;

        /// <summary>탭을 바꾼 뒤: 그 탭의 오브젝트에 트랙을 묶고 공정 0 처음으로</summary>
        public void Bind(SceneBuilder builder, DtTab tab)
        {
            this.builder = builder;
            this.tab = tab;
            clips.Clear();
            foreach (var clip in tab.Clips)
            {
                var list = new List<Bound>(clip.Tracks.Count);
                foreach (var t in clip.Tracks)
                {
                    var go = builder.NodeObject(t.Node);
                    list.Add(new Bound { Track = t, Go = go, Renderer = go != null ? go.GetComponent<MeshRenderer>() : null });
                }
                clips.Add(list);
            }
            Playing = false;
            Seek(0, 0f);
        }

        public void Seek(int step, float time)
        {
            if (!HasClips) return;
            step = ((step % StepCount) + StepCount) % StepCount;
            var changed = step != Step;
            if (changed) foreach (var list in clips) foreach (var b in list) b.LastMaterialKey = -1;   // 다른 클립이 재질을 바꿨을 수 있음
            Step = step;
            Time = Mathf.Clamp(time, 0f, Duration);
            Apply();
            if (changed) StepChanged?.Invoke(Step);
        }

        /// <summary>진행률 0~1 (HTML 의 u)</summary>
        public float Progress
        {
            get => Duration > 0f ? Time / Duration : 0f;
            set => Seek(Step, value * Duration);
        }

        void Update()
        {
            if (!Playing || !HasClips) return;
            var t = Time + UnityEngine.Time.deltaTime * Speed;
            if (t >= Duration) Seek(Step + 1, 0f);
            else { Time = t; Apply(); }
        }

        void Apply()
        {
            if (builder == null || Step >= clips.Count) return;
            foreach (var b in clips[Step])
            {
                if (b.Go == null) continue;
                var tr = b.Go.transform;
                var k = b.Track;
                if (k.PositionTimes is { Length: > 0 } pt)
                {
                    Keyframes.Sample(pt, k.Positions!, 3, Time, false, v3);
                    tr.localPosition = new Vector3(v3[0], v3[1], v3[2]);
                }
                if (k.RotationTimes is { Length: > 0 } rt)
                {
                    Keyframes.Sample(rt, k.Rotations!, 4, Time, true, v4);
                    tr.localRotation = new Quaternion(v4[0], v4[1], v4[2], v4[3]);
                }
                if (k.ScaleTimes is { Length: > 0 } st)
                {
                    Keyframes.Sample(st, k.Scales!, 3, Time, false, v3);
                    tr.localScale = new Vector3(v3[0], v3[1], v3[2]);
                }
                if (k.VisibleTimes is { Length: > 0 } vt)
                {
                    var on = k.Visible![Keyframes.Hold(vt, Time)];
                    if (b.Go.activeSelf != on) b.Go.SetActive(on);
                }
                if (k.MaterialTimes is { Length: > 0 } mt && b.Renderer != null)
                {
                    var i = Keyframes.Hold(mt, Time);
                    if (i != b.LastMaterialKey)
                    {
                        b.LastMaterialKey = i;
                        var ids = k.Materials![i];
                        var mats = new Material[ids.Length];
                        for (var m = 0; m < ids.Length; m++) mats[m] = builder.MaterialAt(ids[m]);
                        b.Renderer.sharedMaterials = mats;
                    }
                }
            }
        }
    }
}
