using System;
using System.Collections.Generic;

internal static class 지도자원배치
{
    public const int 최대구성수 = 27;
    const int 모양수 = 16;
    const int 군락가중치상한 = 460;
    static readonly (int x, int y)[] 이웃 = { (1, 0), (-1, 0), (0, 1), (0, -1) };

    public static int 재화(자원원천종류 종류) => 종류 <= 자원원천종류.큰숲 ? 0 : ((int)종류 - 2) / 2;
    public static int 구성수(자원원천종류 종류) => 종류 switch
    {
        자원원천종류.나무뭉치 => 5,
        자원원천종류.작은숲 => 13,
        자원원천종류.큰숲 => 최대구성수,
        _ => 종류 > 자원원천종류.단일바위 && ((int)종류 & 1) == 1 ? 4 : 1
    };

    public static 자원원천[] 배치(전장지도 지도, 회관시작구역 시작, bool[] 연결, int[] 시련들, 전장지도배치설정 설정)
    {
        var 후보들 = new List<int>();
        for (int i = 0; i < 지도.지형.Length; i++)
            if (연결[i] && 지도.자원터(i) && !시작.보호됨(i)) 후보들.Add(i);
        if (후보들.Count == 0) throw new InvalidOperationException("자원을 배치할 육지가 없습니다.");

        var 후보배열 = 후보들.ToArray();
        var 난수 = new 지도난수(지도.설정.시드, 3);
        var 종류들 = (자원원천종류[])Enum.GetValues(typeof(자원원천종류));
        var 모양들 = 군락모양준비(지도.설정.시드);
        var 가중치 = 원천가중치(지도, 후보배열, 설정.자원중앙가중치);
        int 최대가중치 = 100 + 설정.자원중앙가중치 * 100 + 군락가중치상한;
        var 임시칸들 = new int[최대구성수 - 1];

        for (int 시도 = 0; 시도 < 8; 시도++)
        {
            var 결과 = new List<자원원천>(지도.설정.원천수);
            var 차단 = new bool[지도.지형.Length];
            var 점유 = new bool[지도.지형.Length];
            foreach (int 시련 in 시련들) 표시(시련, 설정.자원과시련간격);
            foreach (var 자원 in 시작.시작자원들) 추가(자원);
            난수.섞기(종류들);
            난수.섞기(후보배열);

            int 외곽수 = 결과.Count;
            int 외곽목표 = Math.Max(외곽수, 지도.설정.원천수 / 4);
            while (결과.Count < 지도.설정.원천수)
            {
                int 번호 = 결과.Count - 시작.시작자원들.Length;
                var 종류 = 번호 < 종류들.Length ? 종류들[번호] : 시도 < 3 ? 일반종류(ref 난수) : 단일종류(ref 난수);
                bool 외곽 = 번호 >= 종류들.Length && 외곽수 < 외곽목표;
                int 칸 = 선택(종류, 외곽);
                if (칸 < 0 && 번호 >= 종류들.Length)
                {
                    종류 = 단일종류(ref 난수);
                    칸 = 선택(종류, 외곽);
                }
                if (칸 < 0) break;
                if (지도.중앙거리(칸) >= 3900) 외곽수++;
                int 주변수 = 구성수(종류) - 1;
                추가(new 자원원천(칸, 종류, 주변수 == 0 ? null : 임시칸들[..주변수]));
            }

            if (결과.Count == 지도.설정.원천수 && 외곽수 >= 외곽목표 && 접근검사()) return 결과.ToArray();

            int 선택(자원원천종류 종류, bool 외곽)
            {
                for (int i = 0; i < 140; i++)
                {
                    int 칸 = 후보배열[난수.범위(후보배열.Length)];
                    if (외곽 && 지도.중앙거리(칸) < 3900) continue;
                    if (난수.범위(최대가중치) < 가중치[칸] && 가능(칸, 종류)) return 칸;
                }
                int 시작번호 = 난수.범위(후보배열.Length);
                for (int i = 0; i < 후보배열.Length; i++)
                {
                    int 칸 = 후보배열[(시작번호 + i) % 후보배열.Length];
                    if ((!외곽 || 지도.중앙거리(칸) >= 3900) && 가능(칸, 종류)) return 칸;
                }
                return -1;
            }

            bool 가능(int 중심, 자원원천종류 종류)
            {
                if (차단[중심]) return false;
                int 수 = 구성수(종류);
                if (수 == 1) return 인접통행(중심);
                int 갈래 = 수 == 4 ? 0 : (int)종류;
                int 시작모양 = 난수.범위(모양수);
                for (int 순번 = 0; 순번 < 모양수; 순번++)
                {
                    var 모양 = 모양들[갈래][(시작모양 + 순번) % 모양수];
                    int i = 0;
                    foreach (var (x, y) in 모양)
                    {
                        int 칸 = 지도.이동(중심, x, y);
                        if (칸 < 0 || !연결[칸] || 차단[칸] || !지도.자원터(칸) || 시작.보호됨(칸) || !인접통행(칸)) break;
                        임시칸들[i++] = 칸;
                    }
                    if (i == 모양.Length) return true;
                }
                return false;
            }

            bool 인접통행(int 중심)
            {
                foreach (var (x, y) in 이웃)
                {
                    int 칸 = 지도.이동(중심, x, y);
                    if (칸 >= 0 && 연결[칸] && !점유[칸]) return true;
                }
                return false;
            }

            bool 접근검사()
            {
                var 접근 = 지도.연결칸들(시작.중심(0), 점유);
                for (int i = 0; i < 전장규칙.최대진영수; i++)
                    if (!접근[시작.중심(i)]) return false;
                foreach (int 시련 in 시련들)
                    if (!접근[시련]) return false;
                foreach (var 원천 in 결과)
                for (int i = 0; i < 구성수(원천.종류); i++)
                {
                    int 중심 = 원천.구성칸(i);
                    bool 통행 = false;
                    foreach (var (x, y) in 이웃)
                    {
                        int 칸 = 지도.이동(중심, x, y);
                        if (칸 >= 0 && 접근[칸]) { 통행 = true; break; }
                    }
                    if (!통행) return false;
                }
                return true;
            }

            void 추가(자원원천 원천)
            {
                결과.Add(원천);
                for (int i = 0; i < 구성수(원천.종류); i++)
                {
                    int 칸 = 원천.구성칸(i);
                    점유[칸] = true;
                    표시(칸, 설정.자원간격);
                }
            }

            void 표시(int 중심, int 반경)
            {
                for (int y = -반경; y <= 반경; y++)
                for (int x = -반경; x <= 반경; x++)
                {
                    if (x * x + y * y >= 반경 * 반경) continue;
                    int 칸 = 지도.이동(중심, x, y);
                    if (칸 >= 0) 차단[칸] = true;
                }
            }
        }
        throw new InvalidOperationException("요청한 자원 원천 수와 배치 간격을 함께 충족할 수 없습니다.");
    }

    static int[] 원천가중치(전장지도 지도, int[] 후보들, int 중앙가중치)
    {
        var 난수 = new 지도난수(지도.설정.시드, 9);
        var 밀집중심 = new int[5 + 지도.너비 / 32];
        for (int i = 0; i < 밀집중심.Length; i++) 밀집중심[i] = 후보들[난수.범위(후보들.Length)];
        int 반경 = 지도.너비 / 8, 반경제곱 = 반경 * 반경;
        var 결과 = new int[지도.지형.Length];
        foreach (int 칸 in 후보들)
        {
            int 밀도 = 반경제곱;
            foreach (int 중심 in 밀집중심) 밀도 = Math.Min(밀도, 지도.거리제곱(칸, 중심));
            결과[칸] = 지도시련배치.가중치(지도, 칸, 중앙가중치) + 군락가중치상한 * (반경제곱 - 밀도) / 반경제곱;
        }
        return 결과;
    }

    static (int x, int y)[][][] 군락모양준비(int 시드)
    {
        var 난수 = new 지도난수(시드, 8);
        var 결과 = new (int x, int y)[4][][];
        for (int 종류 = 0; 종류 < 결과.Length; 종류++)
        {
            결과[종류] = new (int, int)[모양수][];
            int 수 = 종류 == 0 ? 4 : 구성수((자원원천종류)종류);
            int rx = 종류 switch { 0 => 3, 1 => 3, 2 => 4, _ => 6 };
            int ry = 종류 switch { 0 => 2, 1 => 2, 2 => 4, _ => 5 };
            for (int i = 0; i < 모양수; i++)
            {
                var 후보 = new List<(int x, int y)>();
                for (int y = -ry; y <= ry; y++)
                for (int x = -rx; x <= rx; x++)
                    if ((x != 0 || y != 0) && x * x * ry * ry + y * y * rx * rx <= rx * rx * ry * ry + 난수.범위(ry * ry + 1))
                        후보.Add((x, y));

                var 순서 = 후보.ToArray();
                난수.섞기(순서);
                var 칸들 = new HashSet<(int x, int y)> { (0, 0) };
                var 모양 = new List<(int x, int y)>(수 - 1);
                foreach (var (x, y) in 순서)
                {
                    if (종류 == 0 && 이웃칸있음(x, y)) continue;
                    칸들.Add((x, y));
                    if (!가장자리있음(x, y) || !가장자리있음(x - 1, y) || !가장자리있음(x + 1, y)
                        || !가장자리있음(x, y - 1) || !가장자리있음(x, y + 1))
                    {
                        칸들.Remove((x, y));
                        continue;
                    }
                    모양.Add((i % 2 == 0 ? x : y, i % 2 == 0 ? y : x));
                    if (모양.Count == 수 - 1) break;
                }
                if (모양.Count != 수 - 1)
                {
                    if (i == 0) throw new InvalidOperationException("자원 군락 모양을 만들 수 없습니다.");
                    결과[종류][i] = 결과[종류][i - 1];
                    continue;
                }
                결과[종류][i] = 모양.ToArray();

                bool 이웃칸있음(int x, int y) =>
                    칸들.Contains((x + 1, y)) || 칸들.Contains((x - 1, y)) || 칸들.Contains((x, y + 1)) || 칸들.Contains((x, y - 1));
                bool 가장자리있음(int x, int y) =>
                    !칸들.Contains((x, y)) || !칸들.Contains((x + 1, y)) || !칸들.Contains((x - 1, y))
                    || !칸들.Contains((x, y + 1)) || !칸들.Contains((x, y - 1));
            }
        }
        return 결과;
    }

    static 자원원천종류 단일종류(ref 지도난수 난수) => 난수.범위(8) switch
    {
        < 3 => 자원원천종류.단일나무, < 5 => 자원원천종류.단일바위, 5 => 자원원천종류.구리광석,
        6 => 자원원천종류.철광석, _ => 자원원천종류.미네랄광석
    };

    static 자원원천종류 일반종류(ref 지도난수 난수) => 난수.범위(100) switch
    {
        < 16 => 자원원천종류.단일나무, < 26 => 자원원천종류.나무뭉치,
        < 36 => 자원원천종류.작은숲, < 42 => 자원원천종류.큰숲,
        < 56 => 자원원천종류.단일바위, < 62 => 자원원천종류.바위광맥,
        < 72 => 자원원천종류.구리광석, < 76 => 자원원천종류.구리광맥,
        < 85 => 자원원천종류.철광석, < 90 => 자원원천종류.철광맥,
        < 97 => 자원원천종류.미네랄광석, _ => 자원원천종류.미네랄광맥
    };
}
