using System;
using System.Collections;
using System.Globalization;
using System.IO;
using UnityEngine;

public sealed partial class 신들의전쟁
{
    [SerializeField] 전장지도배치설정 지도배치 = 전장지도배치설정.기본;
    [SerializeField, Min(10)] float 지도동기화제한초 = 40;

    전장지도안내 지도안내;
    전장지도 지도데이터;
    byte[] 확정지도데이터;
    string 저장한초기상태, 재동기화데이터;
    string[] 받은지도청크들;
    int 받은지도청크수, 지도생성팀들, 지도준비팀들, 대기팀들, 재동기화팀들;
    readonly int[] 보낼지도청크 = new int[전장규칙.최대진영수];
    double 로딩종료시각, 경기시작시각 = double.PositiveInfinity;
    bool 지도로딩완료, 초기상태발송, 지도생성발송, 지도확인발송;

    int 경기인원 => 입장?.참가직업들?.Length ?? 2;

    IEnumerator 지도로드()
    {
        로딩종료시각 = Time.realtimeSinceStartupAsDouble + 지도동기화제한초;
        if (멀티 && 연결?.서버권한 != true) yield break;
        // 로딩 화면이 먼저 한 프레임 표시된 뒤 타일과 프리팹을 준비한다.
        yield return null;
        if (복귀중 || 연결종료.Length > 0) yield break;
        try
        {
            var 설정 = 입장?.지도설정 ?? default;
            if (!설정.유효) 설정 = 전장지도설정.기본;
            var 배치 = 지도배치.제한();
            지도데이터 = 전장지도.생성(설정, 배치);
            지도데이터.회관들 = new 회관시작구역(지도데이터).회관배치(경기인원, 전장지도설정.새시드(), 배치.회관간격);
            규칙준비(지도데이터);

            if (!멀티)
            {
                지도로딩완료 = true;
                화면전환();
                yield break;
            }
            확정지도데이터 = 전장지도전송.직렬화(지도데이터);
            지도안내 = new 전장지도안내
            {
                설정 = 설정, 배치 = 배치, 회관들 = 지도데이터.회관들, 해시 = 전장지도전송.해시(확정지도데이터)
            };
            int 전체팀 = (1 << 경기인원) - 1;
            대기팀들 = 전체팀 & ~((입장?.AI팀마스크 ?? 0) | ((1 << 연결.원격팀시작) - 1));
            if (!지도참가자전송("M" + JsonUtility.ToJson(지도안내)))
                지도로드실패("참가자에게 맵 생성 정보를 전달하지 못했습니다.");
        }
        catch (Exception 오류)
        {
            Debug.LogException(오류);
            지도로드실패("맵을 생성할 수 없습니다. 맵 크기와 자원 수, 배치 설정을 확인해 주세요.");
        }
    }

    bool 지도참가자전송(string 문장)
    {
        for (int 팀 = 0; 팀 < 경기인원; 팀++)
            if ((대기팀들 & (1 << 팀)) != 0 && !연결.팀에보내기(팀, 문장)) return false;
        return true;
    }

    void 지도로딩갱신()
    {
        if (복귀중 || 연결종료.Length > 0) return;
        if (멀티 && (연결 == null || 연결.오류 != null))
        {
            지도로드실패(연결?.오류 ?? "로딩 중 연결이 끊겼습니다.");
            return;
        }
        if (Time.realtimeSinceStartupAsDouble >= 로딩종료시각)
        {
            지도로드실패("맵 준비 시간이 초과되었습니다.");
            return;
        }
        if (!멀티) return;
        if (연결.서버권한)
        {
            if (지도안내 != null) 호스트지도갱신();
        }
        else 손님지도갱신();
    }

    void 호스트지도갱신()
    {
        for (int 팀 = 0; 팀 < 경기인원; 팀++)
        {
            if ((대기팀들 & (1 << 팀)) == 0 || 연결.원격참가자있음(팀)) continue;
            지도로드실패("참가자가 맵 로딩 중 연결을 종료했습니다.");
            return;
        }
        while (연결.받기(out int 팀, out string 문장))
        {
            if ((uint)팀 >= (uint)경기인원 || (대기팀들 & (1 << 팀)) == 0) continue;
            if (문장 == "L" + 지도안내.해시) 지도생성팀들 |= 1 << 팀;
            else if (문장 == "A" + 지도안내.해시 && 초기상태발송 && (지도생성팀들 & (1 << 팀)) != 0)
                지도준비팀들 |= 1 << 팀;
            else if (문장 == "X" && (재동기화팀들 & (1 << 팀)) == 0 && (지도준비팀들 & (1 << 팀)) == 0)
            {
                재동기화팀들 |= 1 << 팀;
                재동기화데이터 ??= 전장지도전송.압축(확정지도데이터);
            }
        }

        if (!초기상태발송 && 대기팀들 != 0 && 지도생성팀들 == 대기팀들 && 연결.상태전송가능)
        {
            연결.상태보내기("S" + JsonUtility.ToJson(상태));
            초기상태발송 = true;
        }
        if (재동기화데이터 != null && !재동기화전송())
        {
            지도로드실패("맵 재동기화 데이터를 보내지 못했습니다.");
            return;
        }

        if ((지도준비팀들 & 대기팀들) != 대기팀들) return;
        if (double.IsPositiveInfinity(경기시작시각))
        {
            경기시작시각 = 연결.서버시각 + (대기팀들 != 0 ? 1.5 : 0);
            if (!지도참가자전송("G" + 경기시작시각.ToString("R", CultureInfo.InvariantCulture)))
            {
                지도로드실패("참가자에게 경기 시작 시각을 전달하지 못했습니다.");
                return;
            }
        }
        if (연결.서버시각 >= 경기시작시각) 동기화완료();
    }

    bool 재동기화전송()
    {
        int 전체 = (재동기화데이터.Length + 전장지도전송.청크길이 - 1) / 전장지도전송.청크길이;
        if (전체 > 전장지도전송.최대청크수) return false;
        for (int 팀 = 0; 팀 < 경기인원; 팀++)
        {
            int 순번 = 보낼지도청크[팀];
            if ((재동기화팀들 & (1 << 팀)) == 0 || 순번 >= 전체) continue;
            int 시작 = 순번 * 전장지도전송.청크길이;
            string 내용 = 재동기화데이터.Substring(시작, Math.Min(전장지도전송.청크길이, 재동기화데이터.Length - 시작));
            if (!연결.팀에보내기(팀, $"Y{순번},{전체},{내용}")) return false;
            보낼지도청크[팀]++;
        }
        return true;
    }

    void 손님지도갱신()
    {
        try
        {
            while (연결.받기(out int 팀, out string 문장))
            {
                if (팀 != -1) continue;
                if (문장.StartsWith("M", StringComparison.Ordinal) && 지도안내 == null)
                    지도안내수신(문장[1..]);
                else if (문장.StartsWith("Y", StringComparison.Ordinal) && 지도안내 != null && 지도데이터 == null)
                    지도청크수신(문장[1..]);
                else if (문장.StartsWith("S", StringComparison.Ordinal)) 저장한초기상태 = 문장;
                else if (문장.StartsWith("G", StringComparison.Ordinal) && 지도확인발송
                    && double.TryParse(문장.AsSpan(1), NumberStyles.Float, CultureInfo.InvariantCulture, out double 시작)
                    && 시작 >= 0 && !double.IsInfinity(시작)) 경기시작시각 = 시작;
                else if (문장.StartsWith("E", StringComparison.Ordinal)) { 지도로드실패(문장[1..]); return; }
            }
            if (지도데이터 != null && !지도생성발송)
                지도생성발송 = 연결.보내기("L" + 지도안내.해시);
            if (지도데이터 != null && 저장한초기상태 != null)
            {
                if (!손님상태반영(저장한초기상태)) throw new InvalidDataException("서버의 초기 전장 상태가 맵과 일치하지 않습니다.");
                저장한초기상태 = null;
            }
            if (상태 != null && !지도확인발송)
                지도확인발송 = 연결.보내기("A" + 지도안내.해시);
            if (지도확인발송 && 연결.서버시각 >= 경기시작시각) 동기화완료();
        }
        catch (Exception 오류)
        {
            Debug.LogException(오류);
            지도로드실패("맵을 호스트와 동기화하지 못했습니다.");
        }
    }

    void 지도안내수신(string 문장)
    {
        지도안내 = JsonUtility.FromJson<전장지도안내>(문장);
        if (지도안내 == null || !지도안내.설정.유효 || 지도안내.설정.부호 != 입장.지도설정.부호
            || 지도안내.해시?.Length != 44 || 지도안내.회관들?.Length != 경기인원)
            throw new InvalidDataException("호스트의 맵 설정이 잘못되었습니다.");

        전장지도 재생성 = null;
        try
        {
            재생성 = 전장지도.생성(지도안내.설정, 지도안내.배치);
            재생성.회관들 = 지도안내.회관들;
        }
        catch (InvalidOperationException 오류) { Debug.LogWarning(오류.Message); }
        if (재생성 != null && 전장지도전송.해시(전장지도전송.직렬화(재생성)) == 지도안내.해시)
        {
            지도준비(재생성);
            지도데이터 = 재생성;
        }
        else if (!연결.보내기("X"))
            throw new InvalidDataException("호스트에게 맵 재동기화를 요청하지 못했습니다.");
    }

    void 지도청크수신(string 문장)
    {
        var 항목 = 문장.Split(',', 3);
        if (항목.Length != 3 || !int.TryParse(항목[0], out int 순번) || !int.TryParse(항목[1], out int 전체)
            || 전체 is < 1 or > 전장지도전송.최대청크수 || 순번 != 받은지도청크수 || 순번 >= 전체
            || 항목[2].Length is < 1 or > 전장지도전송.청크길이)
            throw new InvalidDataException("잘못된 맵 데이터 조각입니다.");
        받은지도청크들 ??= new string[전체];
        if (받은지도청크들.Length != 전체) throw new InvalidDataException("맵 데이터 길이가 변경되었습니다.");
        받은지도청크들[순번] = 항목[2];
        if (++받은지도청크수 != 전체) return;
        var 복원 = 전장지도전송.복원(string.Concat(받은지도청크들), 지도안내);
        지도준비(복원);
        지도데이터 = 복원;
        받은지도청크들 = null;
    }

    void 동기화완료()
    {
        지도로딩완료 = true;
        확정지도데이터 = null;
        재동기화데이터 = null;
        if (!전장입장.서버빌드) 화면전환();
        if (연결.서버권한) Debug.Log("[DivineWar] MATCH_STARTED");
    }

    void 지도로드실패(string 문장)
    {
        if (연결?.서버권한 == true && 대기팀들 != 0)
            for (int 팀 = 0; 팀 < 경기인원; 팀++)
                if ((대기팀들 & (1 << 팀)) != 0) 연결.팀에보내기(팀, "E" + 문장);
        if (전장입장.서버빌드)
        {
            Debug.LogWarning("[DivineWar] MATCH_INTERRUPTED " + 문장);
            타이틀이동();
        }
        else 연결끊김표시(문장);
    }
}
