using System;
using System.Collections.Generic;
using UnityEngine;

sealed class 전장시야
{
    public const int 칸밀도 = 2;
    const int 그늘반경 = 8;
    const int 반경칸 = 그늘반경 * 칸밀도, 창너비 = 반경칸 * 2 + 1;
    const float 갱신간격 = .1f;

    readonly struct 시야칸
    {
        public readonly int X, Y, 번호, 앞왼쪽, 앞오른쪽;
        public readonly float 비율;
        public readonly byte 둘레;

        public 시야칸(int x, int y, int 앞왼쪽, int 앞오른쪽, float 비율, byte 둘레)
        {
            X = x; Y = y; 번호 = 창번호(x, y);
            this.앞왼쪽 = 앞왼쪽; this.앞오른쪽 = 앞오른쪽;
            this.비율 = 비율; this.둘레 = 둘레;
        }
    }

    static readonly 시야칸[] 시야칸들 = 시야칸만들기();
    readonly Vector2 시작점;
    readonly int 너비, 높이;
    readonly bool[] 덮인칸들, 임시덮개들, 관측자들;
    readonly byte[] 밝기, 범위;
    readonly float[] 이어진시야 = new float[창너비 * 창너비];
    readonly float[] 같은덮개 = new float[창너비 * 창너비];
    int 마지막시드;
    float 마지막시각 = float.NegativeInfinity;

    internal 전장시야(Rect 전장범위, Func<Vector2, bool> 덮개인가)
    {
        시작점 = 전장범위.min;
        너비 = Mathf.CeilToInt(전장범위.width * 칸밀도);
        높이 = Mathf.CeilToInt(전장범위.height * 칸밀도);
        덮인칸들 = new bool[너비 * 높이];
        임시덮개들 = new bool[덮인칸들.Length];
        관측자들 = new bool[덮인칸들.Length];
        밝기 = new byte[덮인칸들.Length];
        범위 = new byte[덮인칸들.Length];
        for (int y = 0; y < 높이; y++)
        for (int x = 0; x < 너비; x++)
            덮인칸들[y * 너비 + x] = 덮개인가(시작점 + new Vector2(x + .5f, y + .5f) / 칸밀도);
    }

    internal static bool 아군시야원(전장대상 대상, int 팀) => 대상 is { 생존: true, 울타리: false, 연습허수아비: false }
        && 대상.팀 == 팀;

    internal void 갱신(전장상태 상태, int 팀)
    {
        if (마지막시드 == 상태.지도시드 && 상태.시간 >= 마지막시각 && 상태.시간 < 마지막시각 + 갱신간격) return;
        마지막시드 = 상태.지도시드;
        마지막시각 = 상태.시간;
        Array.Clear(밝기, 0, 밝기.Length);
        Array.Clear(범위, 0, 범위.Length);
        Array.Clear(관측자들, 0, 관측자들.Length);
        Array.Clear(임시덮개들, 0, 임시덮개들.Length);
        foreach (var 지대 in 상태.지대들)
            if (지대.종류 == 지대종류.수풀) 지대시야반영(지대.위치, 지대.반경, 수풀: true);
        foreach (var 대상 in 상태.대상들)
        {
            if (!아군시야원(대상, 팀)) continue;
            int 번호 = 위치번호(대상.위치);
            if (번호 < 0 || 관측자들[번호]) continue;
            관측자들[번호] = true;
            시야펴기(번호);
        }
        foreach (var 지대 in 상태.지대들)
            if (지대.팀 == 팀 && 지대.종류 == 지대종류.시야) 지대시야반영(지대.위치, 지대.반경, 수풀: false);
    }

    internal bool 가려짐(Vector2 위치)
    {
        int 번호 = 위치번호(위치);
        return 번호 >= 0 && 범위[번호] != 0 && 밝기[번호] < 112;
    }

    internal byte 그늘(int 번호) => (byte)(범위[번호] * (255 - 밝기[번호]) / 255);

    bool 덮인칸(int 번호) => 덮인칸들[번호] || 임시덮개들[번호];

    void 시야펴기(int 관측자)
    {
        int 중심X = 관측자 % 너비, 중심Y = 관측자 / 너비;
        int 중심번호 = 창번호(0, 0);
        이어진시야[중심번호] = 1;
        같은덮개[중심번호] = 덮인칸(관측자) ? 1 : 0;
        범위[관측자] = 밝기[관측자] = 255;
        foreach (var 칸 in 시야칸들)
        {
            int x = 중심X + 칸.X, y = 중심Y + 칸.Y;
            if ((uint)x >= (uint)너비 || (uint)y >= (uint)높이)
            {
                이어진시야[칸.번호] = 같은덮개[칸.번호] = 0;
                continue;
            }

            int 번호 = y * 너비 + x;
            // Blend the two inner cells along the viewing direction to soften the edge of a shadow.
            float 들어온시야 = Mathf.LerpUnclamped(이어진시야[칸.앞왼쪽], 이어진시야[칸.앞오른쪽], 칸.비율);
            float 내부 = 0;
            float 통과한시야 = 들어온시야;
            if (덮인칸(번호))
            {
                내부 = Mathf.LerpUnclamped(같은덮개[칸.앞왼쪽], 같은덮개[칸.앞오른쪽], 칸.비율);
                통과한시야 = Mathf.LerpUnclamped(내부, 들어온시야, .22f);
            }
            같은덮개[칸.번호] = 내부;
            이어진시야[칸.번호] = 통과한시야;
            범위[번호] = Math.Max(범위[번호], 칸.둘레);
            밝기[번호] = Math.Max(밝기[번호], (byte)Mathf.RoundToInt(들어온시야 * 255));
        }
    }

    void 지대시야반영(Vector2 위치, float 반경, bool 수풀)
    {
        var 중심 = (위치 - 시작점) * 칸밀도;
        float 반경값 = 반경 * 칸밀도;
        float 반경제곱 = 반경값 * 반경값;
        int 왼쪽 = Mathf.Max(0, Mathf.FloorToInt(중심.x - 반경값));
        int 오른쪽 = Mathf.Min(너비 - 1, Mathf.FloorToInt(중심.x + 반경값));
        int 아래 = Mathf.Max(0, Mathf.FloorToInt(중심.y - 반경값));
        int 위 = Mathf.Min(높이 - 1, Mathf.FloorToInt(중심.y + 반경값));
        for (int y = 아래; y <= 위; y++)
        for (int x = 왼쪽; x <= 오른쪽; x++)
        {
            if ((new Vector2(x + .5f, y + .5f) - 중심).sqrMagnitude > 반경제곱) continue;
            int 번호 = y * 너비 + x;
            if (수풀) 임시덮개들[번호] = true;
            else 밝기[번호] = 255;
        }
    }

    int 위치번호(Vector2 위치)
    {
        var 거리 = (위치 - 시작점) * 칸밀도;
        int x = Mathf.FloorToInt(거리.x), y = Mathf.FloorToInt(거리.y);
        return (uint)x < (uint)너비 && (uint)y < (uint)높이 ? y * 너비 + x : -1;
    }

    static int 창번호(int x, int y) => (y + 반경칸) * 창너비 + x + 반경칸;

    static 시야칸[] 시야칸만들기()
    {
        var 칸들 = new List<시야칸>();
        for (int 단 = 1; 단 <= 반경칸; 단++)
        for (int y = -단; y <= 단; y++)
        for (int x = -단; x <= 단; x++)
        {
            int 거리제곱 = x * x + y * y;
            if (Mathf.Max(Mathf.Abs(x), Mathf.Abs(y)) != 단 || 거리제곱 > 반경칸 * 반경칸) continue;
            bool 가로 = Mathf.Abs(x) >= Mathf.Abs(y);
            int 앞 = (가로 ? Math.Sign(x) : Math.Sign(y)) * (단 - 1);
            float 옆 = (가로 ? y : x) * (단 - 1f) / 단;
            int 낮음 = Mathf.FloorToInt(옆), 높음 = Mathf.CeilToInt(옆);
            int 앞왼쪽 = 가로 ? 창번호(앞, 낮음) : 창번호(낮음, 앞);
            int 앞오른쪽 = 가로 ? 창번호(앞, 높음) : 창번호(높음, 앞);
            byte 둘레 = (byte)Mathf.RoundToInt(Mathf.SmoothStep(1, 255, (반경칸 - Mathf.Sqrt(거리제곱)) / 2.5f));
            칸들.Add(new 시야칸(x, y, 앞왼쪽, 앞오른쪽, 옆 - 낮음, 둘레));
        }
        return 칸들.ToArray();
    }
}
