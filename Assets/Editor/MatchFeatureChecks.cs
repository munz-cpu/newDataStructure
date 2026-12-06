using System;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;
using UnityEngine.UIElements;

public static class MatchFeatureChecks
{
    const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;
    const BindingFlags StaticPrivate = BindingFlags.NonPublic | BindingFlags.Static;

    [MenuItem("DivineWar/Validation/Multiplayer Hall HUD")]
    public static void RunMultiplayerHallHud()
    {
        var asset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/DivineWar/전장.uxml");
        var hudType = typeof(신들의전쟁).Assembly.GetType("다인회관체력표시");
        var update = hudType.GetMethod("갱신");
        foreach (int count in new[] { 3, 4 })
        for (int local = 0; local < count; local++)
        {
            var root = asset.Instantiate();
            var state = new 전장상태
            {
                진영들 = new 진영상태[count],
                대상들 = new 전장대상[전장규칙.전체칸],
                플레이어이름 = Enumerable.Range(0, count).Select(team => $"Player {team}").ToArray()
            };
            foreach (int team in Enumerable.Range(0, count))
                state.대상들[전장규칙.회관번호(team)] = new 전장대상
                {
                    팀 = team, 종류 = 대상종류.회관, 체력 = 1000 + team, 최대체력 = 2000
                };
            var enemies = Enumerable.Range(0, count).Where(team => team != local).ToArray();
            Func<int, Color> color = _ => Color.white;
            int revealed = enemies[0];
            Func<전장대상, bool> visible = hall => hall.팀 == revealed;
            var hud = Activator.CreateInstance(hudType, root, state, local, color, visible);
            void Update() => update.Invoke(hud, new object[] { state, 65, 20 });
            Label Value(int i) => root.Q($"hall-health-{i}").Q<Label>(className: "hall-health-value");
            Label Name(int i) => root.Q($"hall-health-{i}").Q<Label>(className: "hall-health-team");
            Update();
            Require(root.Q<Label>("hall-health-clock").text == "01:05" && Name(0).text == "내 회관 · 보호 20%"
                && Value(0).text == $"{1000 + local} / 2000", "Own hall and shared clock show current values.");
            Require(root.Q("hall-health-3").style.display.value == (count == 4 ? DisplayStyle.Flex : DisplayStyle.None),
                "The fourth slot is visible only in four-player games.");
            for (int i = 0; i < enemies.Length; i++)
            {
                Require(Name(i + 1).text == $"Player {enemies[i]}", "An enemy hall is bound to the correct faction.");
                Require(Value(i + 1).text == (i == 0 ? $"{1000 + revealed} / 2000" : "미탐사"),
                    "Undiscovered hall HP is concealed.");
            }
            state.대상들[전장규칙.회관번호(revealed)].체력 = 0;
            revealed = enemies[1];
            Update();
            Require(Value(1).text == "탈락" && Value(2).text == $"{1000 + revealed} / 2000"
                && Name(1).text == $"Player {enemies[0]}", "Elimination keeps the faction in its existing slot.");
        }
    }

    [MenuItem("DivineWar/Validation/Match Features")]
    public static void Run()
    {
        using var fixture = new Fixture();
        CheckSprint(fixture);
        using var room = new Fixture(protection: 전장규칙.최대초반보호분 * 60,
            hallHealth: 전장규칙.최대회관체력);
        CheckRoomRules(room);
        CheckTraining(fixture, 대상종류.철거인훈련소, 병과.철거인, 65);
        CheckTraining(fixture, 대상종류.방패병훈련소, 병과.방패병, 420);
        CheckCombat(fixture);
        using var siege = new Fixture();
        CheckBreach(siege);
        var motion = Resources.LoadAll<Sprite>("Buildings/demolition_shield_motion");
        Require(motion.Length == 608, "Missing specialist animation frames.");
        Require(Resources.LoadAll<Sprite>("Buildings/demolition_shield_schools").Length == 4, "Missing specialist school sprites.");
        Debug.Log("[MatchFeatureChecks] Sprint command serialization, room rules, both training paths, conditional damage, stealth, coordinated breaching, and art passed.");
    }

    [MenuItem("DivineWar/Validation/Hosted Four Players")]
    public static void RunFourPlayers()
    {
        foreach (int count in new[] { 3, 4 })
        {
            using var fixture = new Fixture(players: count);
            var state = fixture.State;
            Require(state.진영들.Length == count, "Wrong number of active factions.");
            var halls = Enumerable.Range(0, count).Select(team => state.대상들[전장규칙.회관번호(team)]).ToArray();
            Require(halls.Select(hall => hall.위치).Distinct().Count() == count, "Starting halls overlap.");
            for (int team = 0; team < count; team++)
            {
                var king = state.대상들[전장규칙.왕번호(team)];
                Require(king.팀 == team && fixture.Nav.정적통행가능(king.위치), "Faction king has no walkable start.");
                fixture.Rules.명령(team, new 전장명령 { 종류 = 명령종류.방향이동, 위치 = Vector2.right, 값 = 1 });
                Require(전장규칙.신규훈련소번호(team, 전장규칙.철거인건설) != 전장규칙.신규훈련소번호(team, 전장규칙.방패병건설),
                    "Specialist schools share a slot.");
            }
            fixture.Step(.12f);

            var damage = typeof(전장규칙).GetMethod("피해적용", Private);
            for (int team = 0; team < count - 1; team++)
            {
                int hall = 전장규칙.회관번호(team);
                damage.Invoke(fixture.Rules, new object[] { hall, 10000f, count - 1, true, false });
                Require(!halls[team].생존 && !state.대상들[전장규칙.왕번호(team)].생존, "Lost hall did not eliminate its faction.");
                Require(state.승자 == (team == count - 2 ? count - 1 : -1), "Match ended before the last faction remained.");
                if (state.승자 < 0) fixture.Step(.12f);
            }
        }
        using (var fixture = new Fixture(players: 4))
        {
            for (int id = 0; id < fixture.State.대상들.Length; id++)
                fixture.State.대상들[id] ??= new 전장대상
                {
                    팀 = id % 4, 종류 = 대상종류.병사, 체력 = 97.5f, 최대체력 = 140,
                    위치 = new Vector2(id * .193f, id * .381f), 목적지 = new Vector2(id * .427f, id * .673f),
                    공격시각 = id * .1243f, 병사번호 = id + 1
                };
            string snapshot = "S" + JsonUtility.ToJson(fixture.State);
            var compressed = 전장상태압축.포장(snapshot);
            Require(전장상태압축.풀기(compressed, Encoding.UTF8.GetByteCount(snapshot)) == snapshot, "Four-faction snapshot did not round-trip.");
            Debug.Log($"[MatchFeatureChecks] Four-faction snapshot: {Encoding.UTF8.GetByteCount(snapshot)} bytes → {compressed.Length} bytes.");
        }
        Debug.Log("[MatchFeatureChecks] Three- and four-faction commands, independent starts, elimination and the last-survivor result passed.");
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
        int maxHealth = 전장규칙.최대회관체력;
        Require(fixture.State.대상들[hall].최대체력 == maxHealth, "Room hall health setting was not applied.");
        Require(fixture.State.자원잔량.SequenceEqual(fixture.Resources.Select(source => source.채집한도)),
            "Each resource node must start with its native capacity.");
        Require(fixture.State.초반보호종료 == 전장규칙.최대초반보호분 * 60, "Maximum protection time was not applied.");
        var damage = typeof(전장규칙).GetMethod("피해적용", Private);
        damage.Invoke(fixture.Rules, new object[] { hall, 30f, 0, true, false });
        Require(fixture.State.대상들[hall].체력 == maxHealth, "Opponent damage bypassed the opening protection.");
        damage.Invoke(fixture.Rules, new object[] { hall, 30f, -1, false, false });
        Require(fixture.State.대상들[hall].체력 == maxHealth - 30, "Opening protection prevented neutral damage.");
        fixture.State.시간 = fixture.State.초반보호종료 + 1;
        damage.Invoke(fixture.Rules, new object[] { hall, 30f, 0, true, false });
        Require(fixture.State.대상들[hall].체력 == maxHealth - 60, "Opening protection persisted after its timer.");
        using var small = new Fixture(hallHealth: 전장규칙.최소회관체력);
        Require(small.State.대상들[hall].최대체력 == 전장규칙.최소회관체력 && small.State.초반보호종료 == 0,
            "Minimum room settings were not applied.");
    }

    static void CheckTraining(Fixture fixture, 대상종류 type, 병과 role, int health)
    {
        int school = 전장규칙.신규훈련소번호(0, role == 병과.철거인 ? 전장규칙.철거인건설 : 전장규칙.방패병건설);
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

        public Fixture(int protection = 0, int players = 2, int hallHealth = 전장규칙.기본회관체력)
        {
            scene = EditorSceneManager.OpenPreviewScene("Assets/Scenes/Main.unity");
            var game = scene.GetRootGameObjects().Select(root => root.GetComponentInChildren<신들의전쟁>(true)).First(value => value);
            T Field<T>(string name) => (T)typeof(신들의전쟁).GetField(name, Private).GetValue(game);
            Nav = new 격자길찾기(Field<Tilemap>("바닥타일맵"), Field<Tilemap>("장애물타일맵"));
            Resources = Field<자원지점[]>("자원들");
            var starts = Array.ConvertAll(Field<Transform[]>("시작지점들"), point => (Vector2)point.position);
            var loadouts = Enumerable.Range(0, players).Select(team => (team % 2 == 0 ? 왕직업.지휘관 : 왕직업.아처, 왕직업목록.기본장착)).ToArray();
            Rules = new 전장규칙(Resources, Nav, starts, loadouts, 417,
                회관체력: hallHealth, 보호시간: protection);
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
