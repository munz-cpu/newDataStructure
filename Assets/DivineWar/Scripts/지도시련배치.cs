using System;
using System.Collections.Generic;

internal static class 지도시련배치
{
    public static int[] 배치(전장지도 지도, 회관시작구역 시작구역들, bool[] 연결, 전장지도배치설정 설정)
    {
        // 시련 수만 바뀌면 기존 자리의 접두부를 사용하고 자원 예약도 그대로 유지한다.
        int 수 = 전장지도설정.최대시련수(지도.너비);
        var 후보들 = new List<int>();
        for (int 칸 = 0; 칸 < 지도.지형.Length; 칸++)
            if (연결[칸] && 지도.중앙거리(칸) <= 4900 && 공터(칸)) 후보들.Add(칸);

        var 난수 = new 지도난수(지도.설정.시드, 2);
        var 결과 = new int[수];
        for (int i = 0; i < 수; i++)
        {
            int 전체 = 0;
            foreach (int 칸 in 후보들) 전체 += 가중치(지도, 칸, 설정.시련중앙가중치);
            if (전체 == 0) throw new InvalidOperationException("시련을 배치할 공터가 부족합니다.");
            int 선택 = 난수.범위(전체);
            foreach (int 칸 in 후보들)
            {
                선택 -= 가중치(지도, 칸, 설정.시련중앙가중치);
                if (선택 >= 0) continue;
                결과[i] = 칸;
                break;
            }
            int 위치 = 결과[i];
            후보들.RemoveAll(칸 => 지도.거리제곱(칸, 위치) < 설정.시련간격 * 설정.시련간격);
        }
        return 결과;

        bool 공터(int 중심)
        {
            for (int y = -2; y <= 2; y++)
            for (int x = -2; x <= 2; x++)
            {
                int 칸 = 지도.이동(중심, x, y);
                if (!지도.평지(칸) || 시작구역들.보호됨(칸)) return false;
            }
            return true;
        }
    }

    internal static int 가중치(전장지도 지도, int 칸, int 강도) =>
        100 + 강도 * Math.Max(0, 7200 - 지도.중앙거리(칸)) / 72;
}
