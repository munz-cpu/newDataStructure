using System;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;

public static class MatchFeatureChecks
{
    const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;
    const BindingFlags StaticPrivate = BindingFlags.NonPublic | BindingFlags.Static;

    [MenuItem("DivineWar/Validation/Match Features")]
    public static void Run()
    {
        using var fixture = new Fixture();
        CheckSprint(fixture);
        using var room = new Fixture(protection: 60);
        CheckRoomRules(room);
        CheckTraining(fixture, 대상종류.철거인훈련소, 병과.철거인, 65);
        CheckTraining(fixture, 대상종류.방패병훈련소, 병과.방패병, 340);
        CheckCombat(fixture);
        using var siege = new Fixture();
        CheckBreach(siege);
        var motion = Resources.LoadAll<Sprite>("Buildings/demolition_shield_motion");
        Require(motion.Length == 608, "Missing specialist animation frames.");
        Require(Resources.LoadAll<Sprite>("Buildings/demolition_shield_schools").Length == 4, "Missing specialist school sprites.");
        Debug.Log("[MatchFeatureChecks] Sprint command serialization, room rules, both training paths, conditional damage, stealth, coordinated breaching, and art passed.");
    }

    static void CheckSprint(Fixture fixture)
    {
        var king = fixture.State.대상들[전장규칙.왕번호(1)];
        Vector2 start = king.위치;
        Vector2 destination = new[] { Vector2.right, Vector2.left, Vector2.up, Vector2.down }
            .Select(direction => start + direction * 2).First(fixture.Nav.정적통행가능);
        var heldShift = new 전장명령 { 종류 = 명령종류.방향이동, 값 = 1 };
        fixture.Rules.명령(1, JsonUtility.FromJson<전장명령>(JsonUtility.ToJson(heldShift)));
        fixture.Rules.명령(1, new 전장명령 { 종류 = 명령종류.이동, 위치 = destination });
        fixture.Step(.52f);
        Require((king.위치 - start).sqrMagnitude > .1f && fixture.State.진영들[1].스태미나 < 95,
            "A remote click-to-move sprint did not drain authoritative stamina.");
        fixture.Rules.명령(1, new 전장명령 { 종류 = 명령종류.방향이동 });
        float remaining = fixture.State.진영들[1].스태미나;
        fixture.Step(.2f);
        Require(fixture.State.진영들[1].스태미나 >= remaining, "Releasing Shift kept draining stamina.");
    }

    static void CheckRoomRules(Fixture fixture)
    {
        int hall = 전장규칙.회관번호(1);
        Require(fixture.State.대상들[hall].최대체력 == 2025, "Room hall health setting was not applied.");
        Require(fixture.State.자원잔량.Zip(fixture.Resources, (stock, point) => stock == point.채집한도 * 2).All(result => result),
            "Room resource setting was not applied.");
        var damage = typeof(전장규칙).GetMethod("피해적용", Private);
        damage.Invoke(fixture.Rules, new object[] { hall, 30f, 0, true, false });
        Require(fixture.State.대상들[hall].체력 == 2025, "Opponent damage bypassed the opening protection.");
        damage.Invoke(fixture.Rules, new object[] { hall, 30f, -1, false, false });
        Require(fixture.State.대상들[hall].체력 == 1995, "Opening protection prevented neutral damage.");
        fixture.State.시간 = 61;
        damage.Invoke(fixture.Rules, new object[] { hall, 30f, 0, true, false });
        Require(fixture.State.대상들[hall].체력 == 1965, "Opening protection persisted after its timer.");
    }

    static void CheckTraining(Fixture fixture, 대상종류 type, 병과 role, int health)
    {
        int school = 전장규칙.신규훈련소시작칸 + (role == 병과.철거인 ? 0 : 4);
        int soldier = 전장규칙.병사시작칸 + (role == 병과.철거인 ? 0 : 1);
        Vector2 basePosition = fixture.State.대상들[전장규칙.회관번호(0)].위치;
        Vector2 entrance = new[] { Vector2.down, Vector2.up, Vector2.left, Vector2.right }
            .Select(direction => basePosition + direction * (role == 병과.철거인 ? 3 : 5))
            .First(fixture.Nav.정적통행가능);
        fixture.Place(school, 0, type, entrance, 320);
        fixture.Place(soldier, 0, 대상종류.병사, entrance + Vector2.down, 140);
        fixture.Rules.명령(0, new 전장명령 { 종류 = 명령종류.주민훈련, 값 = school, 부대 = new[] { soldier } });
        fixture.Step(2.6f);
        var trained = fixture.State.대상들[soldier];
        Require(trained.병과 == role && trained.최대체력 == health && trained.힘 == 2, "Wrong stats after training " + role);
    }

    static void CheckCombat(Fixture fixture)
    {
        var demolition = fixture.State.대상들[전장규칙.병사시작칸];
        var protection = fixture.State.대상들[전장규칙.병사시작칸 + 1];
        var damage = typeof(전장규칙).GetMethod("건물기본공격피해", StaticPrivate);
        float Against(대상종류 target) => (float)damage.Invoke(null, new object[] { demolition, new 전장대상 { 종류 = target }, 7f });
        Require(Against(대상종류.주민) == 7 && Against(대상종류.회관) == 35 && Against(대상종류.돌울타리) == 60,
            "Demolition damage was not specific to building and fence targets.");
        var arrows = typeof(전장규칙).GetMethod("화살방어배율", StaticPrivate);
        Require((float)arrows.Invoke(null, new object[] { protection }) == .55f, "Shield infantry did not resist arrows.");
        var visibility = typeof(전장규칙).GetMethod("전투대상보임", StaticPrivate);
        var scout = fixture.State.대상들[전장규칙.왕번호(1)];
        demolition.은신 = true;
        scout.위치 = demolition.위치 + Vector2.right * 6;
        Require(!(bool)visibility.Invoke(null, new object[] { fixture.State, null, 1, demolition }), "Far opponent saw a camouflaged unit.");
        scout.위치 = demolition.위치 + Vector2.right * 2;
        Require((bool)visibility.Invoke(null, new object[] { fixture.State, null, 1, demolition }), "Close opponent failed to reveal camouflage.");
    }

    static void CheckBreach(Fixture fixture)
    {
        Vector2 center = Vector2.zero;
        bool found = false;
        for (int y = -12; y <= 12 && !found; y++)
        for (int x = -14; x <= 14 && !found; x++)
        {
            center = fixture.Nav.중심정렬(new Vector2(x, y));
            found = Enumerable.Range(-5, 11).All(dx => Enumerable.Range(-4, 9)
                .All(dy => fixture.Nav.정적통행가능(center + new Vector2(dx, dy))));
        }
        Require(found, "No open ground for the fence breach fixture.");
        int target = 전장규칙.왕번호(1) + 2;
        fixture.Place(target, 1, 대상종류.제재소, center + Vector2.right * 4, 210);
        int firstFence = 전장규칙.울타리시작칸 + 전장규칙.울타리제한;
        for (int i = 0; i < 7; i++)
            fixture.Place(firstFence + i, 1, 대상종류.돌울타리, center + Vector2.up * (i - 3), 160);
        int selected = 전장규칙.병사시작칸;
        for (int i = 0; i < 5; i++)
        {
            fixture.Place(selected + i, 0, 대상종류.병사, center + new Vector2(-3, (i - 2) * .7f), 65);
            fixture.State.대상들[selected + i].병과 = 병과.철거인;
            fixture.State.대상들[selected + i].힘 = 2;
        }
        fixture.Rules.명령(0, new 전장명령 { 종류 = 명령종류.공격, 값 = target, 부대 = new[] { selected } });
        int fence = fixture.State.대상들[selected].표적;
        Require(fence >= firstFence && fence < firstFence + 7, "The army detoured instead of breaching the weaker route.");
        Require(Enumerable.Range(selected, 5).All(slot => fixture.State.대상들[slot].표적 == fence),
            "Nearby idle troops did not receive the same fence target.");
    }

    static void Require(bool condition, string error)
    {
        if (!condition) throw new InvalidOperationException(error);
    }

    sealed class Fixture : IDisposable
    {
        readonly UnityEngine.SceneManagement.Scene scene;
        readonly MethodInfo place = typeof(전장규칙).GetMethod("배치", Private);
        public readonly 전장규칙 Rules;
        public readonly 격자길찾기 Nav;
        public readonly 자원지점[] Resources;
        public 전장상태 State => Rules.상태;

        public Fixture(int protection = 0)
        {
            scene = EditorSceneManager.OpenPreviewScene("Assets/Scenes/Main.unity");
            var game = scene.GetRootGameObjects().Select(root => root.GetComponentInChildren<신들의전쟁>(true)).First(value => value);
            T Field<T>(string name) => (T)typeof(신들의전쟁).GetField(name, Private).GetValue(game);
            Nav = new 격자길찾기(Field<Tilemap>("바닥타일맵"), Field<Tilemap>("장애물타일맵"));
            Resources = Field<자원지점[]>("자원들");
            var starts = Array.ConvertAll(Field<Transform[]>("시작지점들"), point => (Vector2)point.position);
            Rules = new 전장규칙(Resources, Nav, starts, 왕직업.지휘관, 왕직업.아처, 417,
                자원생성률: 200, 회관체력률: 150, 보호시간: protection);
            foreach (var team in State.진영들) Array.Fill(team.재화, 10000);
        }

        public void Place(int slot, int team, 대상종류 type, Vector2 point, float hp) =>
            place.Invoke(Rules, new object[] { slot, team, type, point, hp });

        public void Step(float time)
        {
            for (int i = 0; i < Mathf.CeilToInt(time / .04f); i++) Rules.진행(.04f, false);
        }

        public void Dispose() => EditorSceneManager.ClosePreviewScene(scene);
    }
}
