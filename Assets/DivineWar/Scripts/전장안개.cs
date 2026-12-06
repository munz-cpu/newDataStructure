using System;
using System.Collections.Generic;
using UnityEngine;

sealed class 전장안개 : IDisposable
{
    const int 칸밀도 = 전장시야.칸밀도;
    public const float 시야반경 = 6f;
    const float 갱신간격 = .1f;
    const float 안개걷힘시간 = .55f;
    const float 그늘전환시간 = .15f;
    static readonly int 그늘진행속성 = Shader.PropertyToID("_ShadowProgress");
    static readonly Color32 미탐사 = new(0, 0, 0, 255);
    static readonly Color32 지도미탐사 = new(39, 27, 20, 255);

    readonly Rect 전장범위;
    readonly 전장지형 지형;
    readonly int 너비, 높이;
    readonly Color32[] 픽셀, 지도픽셀, 지형색;
    readonly byte[] 수면농도;
    readonly bool[] 탐사한칸, 바다칸;
    readonly List<(int 번호, float 시작시간)> 걷히는칸 = new();
    readonly Material 재질;
    readonly Sprite 구름;
    readonly SpriteRenderer 안개그림;
    float 다음갱신, 그늘변경시각 = float.NegativeInfinity;
    bool 그늘픽셀변경;

    public Texture2D 탐사지도 { get; }
    public Texture2D 전장지도 { get; }

    public 전장안개(Transform 부모, Rect 전장범위, 전장지형 지형)
    {
        this.전장범위 = 전장범위;
        this.지형 = 지형;
        너비 = Mathf.CeilToInt(전장범위.width * 칸밀도);
        높이 = Mathf.CeilToInt(전장범위.height * 칸밀도);
        픽셀 = new Color32[너비 * 높이];
        탐사한칸 = new bool[픽셀.Length];
        Array.Fill(픽셀, 미탐사);
        탐사지도 = new Texture2D(너비, 높이, TextureFormat.RGBA32, false, true)
        {
            name = "전장 탐사 지도",
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };
        지도픽셀 = new Color32[픽셀.Length];
        지형색 = new Color32[픽셀.Length];
        수면농도 = new byte[픽셀.Length];
        바다칸 = new bool[픽셀.Length];
        for (int y = 0; y < 높이; y++)
        for (int x = 0; x < 너비; x++)
        {
            int 번호 = y * 너비 + x;
            var 위치 = 전장범위.min + new Vector2(x + .5f, y + .5f) / 칸밀도;
            수면농도[번호] = 지형.해안수면농도(위치);
            바다칸[번호] = 수면농도[번호] >= 128;
            지형색[번호] = 지형.바다인가(위치) ? 전장지형.미니맵해변색 : 지형.지도색(위치);
            if (바다칸[번호]) 픽셀[번호].a = 0;
            지도픽셀[번호] = 지도색(번호, 255);
        }
        탐사지도.SetPixels32(픽셀);
        탐사지도.Apply();
        전장지도 = new Texture2D(너비, 높이, TextureFormat.RGBA32, false)
        {
            name = "전장 미니맵",
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };
        전장지도.SetPixels32(지도픽셀);
        전장지도.Apply();

        var 무늬 = Resources.Load<Texture2D>("battle-fog");
        var 셰이더 = Resources.Load<Shader>("전장 안개");
        재질 = new Material(셰이더);
        재질.SetTexture("_Exploration", 탐사지도);
        구름 = Sprite.Create(무늬, new Rect(0, 0, 무늬.width, 무늬.height),
            new Vector2(.5f, .5f), 무늬.width, 0, SpriteMeshType.FullRect);

        var 오브젝트 = new GameObject("전장 안개");
        오브젝트.transform.SetParent(부모, false);
        오브젝트.transform.position = 전장범위.center;
        오브젝트.transform.localScale = new Vector3(전장범위.width, 전장범위.height, 1);
        안개그림 = 오브젝트.AddComponent<SpriteRenderer>();
        안개그림.sharedMaterial = 재질;
        안개그림.sprite = 구름;
        안개그림.sortingOrder = short.MaxValue;
    }

    public bool 보이기 { set => 안개그림.enabled = value; }

    Color32 지도색(int 번호, byte 안개량) =>
        Color32.Lerp(Color32.Lerp(지형색[번호], 지도미탐사, 안개량 / 255f), 전장지형.미니맵바다색, 수면농도[번호] / 255f);

    public bool 탐사됨(Vector2 위치)
    {
        int x = Mathf.FloorToInt((위치.x - 전장범위.xMin) * 칸밀도);
        int y = Mathf.FloorToInt((위치.y - 전장범위.yMin) * 칸밀도);
        return x >= 0 && x < 너비 && y >= 0 && y < 높이 && 탐사한칸[y * 너비 + x];
    }

    public bool 갱신(전장상태 상태, int 내팀, float 현재시간)
    {
        if (현재시간 < 다음갱신) return false;
        다음갱신 = 현재시간 + 갱신간격;

        그늘갱신(지형.수풀뒤시야(상태, 내팀), 현재시간);
        bool 변경 = false;
        foreach (var 대상 in 상태.대상들)
            if (전장시야.아군시야원(대상, 내팀)) 탐사(대상.위치, 시야반경);
        foreach (var 지대 in 상태.지대들)
            if (지대.팀 == 내팀 && 지대.종류 == 지대종류.시야) 탐사(지대.위치, 지대.반경);
        void 탐사(Vector2 위치, float 거리)
        {
            var 중심 = (위치 - 전장범위.min) * 칸밀도;
            float 반경 = 거리 * 칸밀도;
            int 왼쪽 = Mathf.Max(0, Mathf.FloorToInt(중심.x - 반경));
            int 오른쪽 = Mathf.Min(너비 - 1, Mathf.FloorToInt(중심.x + 반경));
            int 아래 = Mathf.Max(0, Mathf.FloorToInt(중심.y - 반경));
            int 위 = Mathf.Min(높이 - 1, Mathf.FloorToInt(중심.y + 반경));
            for (int y = 아래; y <= 위; y++)
            for (int x = 왼쪽; x <= 오른쪽; x++)
            {
                int 번호 = y * 너비 + x;
                var 차이 = new Vector2(x + .5f, y + .5f) - 중심;
                if (바다칸[번호] || 탐사한칸[번호] || 차이.sqrMagnitude > 반경 * 반경) continue;
                탐사한칸[번호] = true;
                걷히는칸.Add((번호, 현재시간));
                변경 = true;
            }
        }

        return 변경;
    }

    public void 제거된수풀반영(List<Vector2> 칸들, int 시작)
    {
        for (int i = 시작; i < 칸들.Count; i++)
        {
            var 중심 = (칸들[i] - 전장범위.min) * 칸밀도;
            int 왼쪽 = Mathf.Max(0, Mathf.FloorToInt(중심.x - 칸밀도 * .5f));
            int 오른쪽 = Mathf.Min(너비, Mathf.CeilToInt(중심.x + 칸밀도 * .5f));
            int 아래 = Mathf.Max(0, Mathf.FloorToInt(중심.y - 칸밀도 * .5f));
            int 위 = Mathf.Min(높이, Mathf.CeilToInt(중심.y + 칸밀도 * .5f));
            for (int y = 아래; y < 위; y++)
            for (int x = 왼쪽; x < 오른쪽; x++)
            {
                int 번호 = y * 너비 + x;
                var 위치 = 전장범위.min + new Vector2(x + .5f, y + .5f) / 칸밀도;
                지형색[번호] = 지형.지도색(위치);
                지도픽셀[번호] = 지도색(번호, 픽셀[번호].a);
            }
        }
        전장지도.SetPixels32(지도픽셀);
        전장지도.Apply();
    }

    void 그늘갱신(전장시야 시야, float 현재시간)
    {
        for (int i = 0; i < 픽셀.Length; i++)
        {
            if (바다칸[i] || 픽셀[i].g == 시야.그늘(i)) continue;

            float 진행 = Mathf.SmoothStep(0, 1, (현재시간 - 그늘변경시각) / 그늘전환시간);
            // Preserve the currently displayed value when a new sight update interrupts a fade.
            for (int 번호 = 0; 번호 < 픽셀.Length; 번호++)
            {
                픽셀[번호].r = (byte)Mathf.RoundToInt(Mathf.LerpUnclamped(픽셀[번호].r, 픽셀[번호].g, 진행));
                픽셀[번호].g = 바다칸[번호] ? (byte)0 : 시야.그늘(번호);
            }
            그늘변경시각 = 현재시간;
            그늘픽셀변경 = true;
            return;
        }
    }

    public bool 페이드갱신(float 현재시간)
    {
        bool 변경 = false;
        int 완료한칸 = 0;
        foreach (var (번호, 시작시간) in 걷히는칸)
        {
            float 진행률 = (현재시간 - 시작시간) / 안개걷힘시간;
            if (진행률 >= 1) 완료한칸++;
            byte 불투명도 = (byte)Mathf.RoundToInt(Mathf.SmoothStep(255, 0, 진행률));
            if (픽셀[번호].a == 불투명도) continue;
            픽셀[번호].a = 불투명도;
            if (!바다칸[번호]) 지도픽셀[번호] = 지도색(번호, 불투명도);
            변경 = true;
        }

        // 발견한 순서로 추가하므로 완료한 칸은 항상 목록 앞에 있다.
        if (완료한칸 > 0) 걷히는칸.RemoveRange(0, 완료한칸);
        재질.SetFloat(그늘진행속성, Mathf.Clamp01((현재시간 - 그늘변경시각) / 그늘전환시간));
        if (변경 || 그늘픽셀변경)
        {
            탐사지도.SetPixels32(픽셀);
            탐사지도.Apply();
            그늘픽셀변경 = false;
        }
        if (!변경) return false;
        전장지도.SetPixels32(지도픽셀);
        전장지도.Apply();
        return true;
    }

    public void Dispose()
    {
        UnityEngine.Object.Destroy(안개그림.gameObject);
        UnityEngine.Object.Destroy(구름);
        UnityEngine.Object.Destroy(재질);
        UnityEngine.Object.Destroy(탐사지도);
        UnityEngine.Object.Destroy(전장지도);
    }
}
