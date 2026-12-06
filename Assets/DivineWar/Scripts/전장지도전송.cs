using System;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;

[Serializable]
internal sealed class 전장지도안내
{
    public 전장지도설정 설정;
    public 전장지도배치설정 배치;
    public int[] 회관들;
    public string 해시;
}

internal static class 전장지도전송
{
    public const int 청크길이 = 1400;
    public const int 최대청크수 = 40;

    public static byte[] 직렬화(전장지도 지도)
    {
        using var 메모리 = new MemoryStream();
        using var 기록 = new BinaryWriter(메모리);
        기록.Write(지도.설정.너비);
        기록.Write(지도.설정.원천수);
        기록.Write(지도.설정.시드);
        기록.Write(지도.설정.시련수);
        기록.Write(지도.지형);
        foreach (var 원천 in 지도.원천들)
        {
            기록.Write((ushort)원천.칸);
            기록.Write((byte)원천.종류);
            for (int i = 1; i < 지도자원배치.구성수(원천.종류); i++) 기록.Write((ushort)원천.구성칸(i));
        }
        foreach (int 시련 in 지도.시련들) 기록.Write((ushort)시련);
        기록.Write((byte)지도.회관들.Length);
        foreach (int 회관 in 지도.회관들) 기록.Write((ushort)회관);
        return 메모리.ToArray();
    }

    public static string 해시(byte[] 데이터)
    {
        using var 알고리즘 = SHA256.Create();
        return Convert.ToBase64String(알고리즘.ComputeHash(데이터));
    }

    public static string 압축(byte[] 데이터)
    {
        using var 메모리 = new MemoryStream();
        using (var 압축기 = new DeflateStream(메모리, CompressionLevel.Fastest, true))
            압축기.Write(데이터, 0, 데이터.Length);
        return Convert.ToBase64String(메모리.ToArray());
    }

    public static 전장지도 복원(string 전송값, 전장지도안내 안내)
    {
        if (전송값.Length > 청크길이 * 최대청크수) throw new InvalidDataException("맵 데이터가 너무 큽니다.");
        var 지도 = new 전장지도(안내.설정);
        int 최소길이 = 16 + 지도.지형.Length + 안내.설정.원천수 * 3 + 안내.설정.시련수 * 2 + 1 + 안내.회관들.Length * 2;
        int 최대길이 = 최소길이 + 안내.설정.원천수 * (지도자원배치.최대구성수 - 1) * 2;
        var 데이터 = new byte[최대길이];
        using var 압축값 = new MemoryStream(Convert.FromBase64String(전송값));
        using var 압축기 = new DeflateStream(압축값, CompressionMode.Decompress);
        int 읽은길이 = 0;
        while (읽은길이 < 최대길이)
        {
            int 읽은수 = 압축기.Read(데이터, 읽은길이, 최대길이 - 읽은길이);
            if (읽은수 == 0) break;
            읽은길이 += 읽은수;
        }
        if (읽은길이 < 최소길이 || 압축기.ReadByte() != -1)
            throw 형식오류();
        Array.Resize(ref 데이터, 읽은길이);
        if (해시(데이터) != 안내.해시)
            throw new InvalidDataException("재전송한 맵의 해시가 일치하지 않습니다.");

        using var 기록 = new BinaryReader(new MemoryStream(데이터));
        if (기록.ReadInt32() != 안내.설정.너비 || 기록.ReadInt32() != 안내.설정.원천수
            || 기록.ReadInt32() != 안내.설정.시드 || 기록.ReadInt32() != 안내.설정.시련수) throw 형식오류();
        기록.Read(지도.지형, 0, 지도.지형.Length);
        foreach (byte 값 in 지도.지형)
            if (값 > (byte)지형칸종류.여울) throw 형식오류();

        지도.원천들 = new 자원원천[안내.설정.원천수];
        지도.시련들 = new int[안내.설정.시련수];
        지도.회관들 = new int[안내.회관들.Length];
        var 점유칸 = new bool[지도.지형.Length];
        for (int i = 0; i < 지도.원천들.Length; i++)
        {
            int 중심 = 안전칸(원천: true);
            byte 종류 = 기록.ReadByte();
            if (종류 > (byte)자원원천종류.미네랄광맥) throw 형식오류();
            점유(중심);
            int 수 = 지도자원배치.구성수((자원원천종류)종류) - 1;
            var 주변 = 수 == 0 ? null : new int[수];
            for (int j = 0; j < 수; j++)
            {
                주변[j] = 안전칸(원천: true);
                점유(주변[j]);
            }
            지도.원천들[i] = new 자원원천(중심, (자원원천종류)종류, 주변);
        }
        for (int i = 0; i < 지도.시련들.Length; i++) 점유(지도.시련들[i] = 안전칸());
        if (기록.ReadByte() != 지도.회관들.Length) throw 형식오류();
        for (int i = 0; i < 지도.회관들.Length; i++)
        {
            지도.회관들[i] = 안전칸();
            if (지도.회관들[i] != 안내.회관들[i]) throw 형식오류();
            점유(지도.회관들[i]);
        }
        if (기록.BaseStream.Position != 데이터.Length) throw 형식오류();
        return 지도;

        int 안전칸(bool 원천 = false)
        {
            int 칸 = 기록.ReadUInt16();
            if (칸 >= 지도.지형.Length || !(원천 ? 지도.자원터(칸) : 지도.평지(칸))) throw 형식오류();
            return 칸;
        }

        void 점유(int 칸)
        {
            if (점유칸[칸]) throw 형식오류();
            점유칸[칸] = true;
        }
    }

    static InvalidDataException 형식오류() => new("맵 데이터 형식이 잘못되었습니다.");
}
