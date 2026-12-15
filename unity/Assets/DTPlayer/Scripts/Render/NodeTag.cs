#nullable enable
using DTPlayer.Core.Scene;
using UnityEngine;

namespace DTPlayer.App.Render
{
    /// <summary>씬 노드 표시: 원본 노드 번호 · 출처 정보 · 절개 보기 표시(cut = 절개 때 숨김, fill = 절개 때만 보임) · 형상 번호</summary>
    public sealed class NodeTag : MonoBehaviour
    {
        public int Index;
        public int Mesh = -1;
        public DtInfo? Info;
        public string? Cut;
        public string? Fill;
        public bool OriginallyHidden;

        /// <summary>자기 또는 가장 가까운 부모의 정보 (HTML 트윈의 클릭 규칙과 같음)</summary>
        public DtInfo? FindInfo()
        {
            for (var t = transform; t != null; t = t.parent)
                if (t.TryGetComponent<NodeTag>(out var tag) && tag.Info != null) return tag.Info;
            return null;
        }
    }
}
