#if DIVINEWAR_RELAY_SMOKE && !UNITY_EDITOR && !DIVINEWAR_PRODUCTION
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using TMPro;
using Unity.Services.Authentication;
using Unity.Services.Core;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.UIElements;
using Button = UnityEngine.UI.Button;

static class RelaySmoke
{
    const int HostedSeed = -1730044;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static async void Start()
    {
        string dir = Environment.GetEnvironmentVariable("DIVINEWAR_SMOKE_DIR");
        if (string.IsNullOrEmpty(dir)) return;
        string role = Environment.GetEnvironmentVariable("DIVINEWAR_SMOKE_ROLE");
        try
        {
            if (role == "offline")
            {
                var title = UnityEngine.Object.FindFirstObjectByType<타이틀화면>();
                Field<Button>(title, "시작버튼").onClick.Invoke();
                await Until(() => SceneManager.GetActiveScene().name == "Main", "enter solo game");
                var game = UnityEngine.Object.FindFirstObjectByType<신들의전쟁>();
                await Until(() => Field<bool>(game, "전투중") && Field<전장상태>(game, "상태").시간 > 0,
                    "advance solo simulation");
                if (Field<bool>(game, "멀티") || UnityServices.State != ServicesInitializationState.Uninitialized)
                    throw new InvalidOperationException("Solo game initialized online services.");
                SceneManager.LoadScene("Title");
                await Until(() => UnityEngine.Object.FindFirstObjectByType<타이틀화면>() != null, "leave solo game");
                File.WriteAllText(Path.Combine(dir, "offline.passed"), "Solo game passed.");
                Application.Quit(0);
                return;
            }
            bool hosted = role is "host" or "guest" or "guest2" or "guest3";
            if (!hosted && role is not ("first" or "second")) throw new ArgumentException("Invalid smoke player role.");
            int count = hosted && Environment.GetEnvironmentVariable("DIVINEWAR_SMOKE_PLAYERS") == "4" ? 4 : 2;
            int seats = hosted && Environment.GetEnvironmentVariable("DIVINEWAR_SMOKE_SEATS") == "4" ? 4 : count;
            var peers = hosted ? new[] { "host", "guest", "guest2", "guest3" }.Take(count).ToArray() : new[] { "first", "second" };
            if (!peers.Contains(role)) throw new ArgumentException("Smoke role does not match the expected player count.");
            for (int round = 1; round <= 2; round++)
                await PlayRound(dir, round, role, peers, seats);
            File.WriteAllText(Path.Combine(dir, role + ".passed"), "Both games passed.");
            Application.Quit(0);
        }
        catch (Exception e)
        {
            Debug.LogError($"Relay smoke failed ({role}): {e}");
            Application.Quit(1);
        }
    }

    static async Task PlayRound(string root, int round, string role, string[] peers, int seats)
    {
        string dir = Path.Combine(root, round.ToString());
        Directory.CreateDirectory(dir);
        var title = UnityEngine.Object.FindFirstObjectByType<타이틀화면>();
        var input = Field<TMP_InputField>(title, "참가코드");
        string codeFile = Path.Combine(dir, "host.code");
        if (role == "host")
        {
            var create = Field<Button>(title, "방생성버튼");
            create.onClick.Invoke();
            await Until(() => Field<참가연결>(title, "연결")?.방주인 == true && !string.IsNullOrEmpty(input.text),
                "create a room and show its invitation", title);
            if (create.interactable || !input.readOnly)
                throw new InvalidOperationException("Room creation must be disabled while waiting for a guest.");
            if (Field<int>(title, "방자리수") != 2)
                throw new InvalidOperationException("A hosted room must start with one guest seat.");
            var resize = typeof(타이틀화면).GetMethod("방자리수변경", BindingFlags.Instance | BindingFlags.NonPublic);
            for (int i = 2; i < seats; i++) resize.Invoke(title, new object[] { 1 });
            if (Field<int>(title, "방자리수") != seats)
                throw new InvalidOperationException("Could not resize the hosted room.");
            Publish(codeFile, input.text);
            await Until(() => Field<int>(title, "참가마스크") == (1 << peers.Length) - 1, "wait for all players", title);
            var ui = Field<VisualElement>(title, "타이틀루트");
            ui.Q<SliderInt>("map-width").value = 173;
            ui.Q<SliderInt>("hall-health").value = 4200;
            ui.Q<SliderInt>("resource-count").value = 235;
            ui.Q<SliderInt>("trial-count").value = 5;
            ui.Q<TextField>("map-seed").value = HostedSeed.ToString();
            ui.Q<SliderInt>("peace-time").value = 22;
            await ReadyButton(title);
        }
        else
        {
            string invitation = null;
            await Until(() => (invitation = role.StartsWith("guest", StringComparison.Ordinal)
                    ? File.Exists(codeFile) ? File.ReadAllText(codeFile) : null
                    : ServerCode(Path.Combine(root, "server.log"), round)) != null,
                "wait for a room invitation");
            input.text = invitation;
            Field<Button>(title, "참가버튼").onClick.Invoke();
            await ReadyButton(title);
        }

        await Until(() => SceneManager.GetActiveScene().name == "Main", "enter Main", title);
        var game = UnityEngine.Object.FindFirstObjectByType<신들의전쟁>();
        await Until(() => Field<bool>(game, "전투중"), "receive initial battle state");
        int team = Field<int>(game, "내팀");
        bool authority = Field<전장규칙>(game, "규칙") != null;
        var state = Field<전장상태>(game, "상태");
        if (team < 0 || team >= seats || state.진영들.Length != seats
            || authority != (role == "host") || (role == "host" && team != 0))
            throw new InvalidOperationException("Unexpected team or simulation authority.");
        bool hosted = peers[0] == "host";
        if (state.지도크기 != (hosted ? 173 : 전장규칙.기본지도너비)
            || state.자원원천개수 != (hosted ? 235 : 120)
            || state.자원잔량.Length <= state.자원원천개수
            || state.시련들.Length != (hosted ? 5 : 4)
            || (hosted && state.지도시드 != HostedSeed)
            || state.초반보호종료 != (hosted ? 22 * 60 : 0)
            || state.대상들[전장규칙.회관번호(team)].최대체력 != (hosted ? 4200 : 전장규칙.기본회관체력))
            throw new InvalidOperationException("The absolute room values were not applied and replicated.");

        string mapHash = Field<전장지도안내>(game, "지도안내").해시;
        Publish(Path.Combine(dir, role + ".map"), mapHash);
        Publish(Path.Combine(dir, role + ".team"), team.ToString());
        await Until(() => peers.All(peer => File.Exists(Path.Combine(dir, peer + ".team"))), "peer team assignment");
        var humanTeams = peers.Select(peer => int.Parse(File.ReadAllText(Path.Combine(dir, peer + ".team")))).ToArray();
        if (peers.Any(peer => File.ReadAllText(Path.Combine(dir, peer + ".map")) != mapHash))
            throw new InvalidOperationException("Players received different verified maps.");
        if (humanTeams.Distinct().Count() != peers.Length)
            throw new InvalidOperationException("Clients received duplicate factions.");
        var aiTeams = Enumerable.Range(0, seats).Except(humanTeams).ToArray();
        if (aiTeams.Any(aiTeam => state.플레이어이름[aiTeam] != $"AI{aiTeam}"))
            throw new InvalidOperationException("An empty seat did not become its named AI faction.");
        if (state.진영색.Distinct().Count() != seats)
            throw new InvalidOperationException("Factions received duplicate colors.");
#if !DIVINEWAR_LOCAL_QA
        Publish(Path.Combine(dir, role + ".id"), AuthenticationService.Instance.PlayerId);
        await Until(() => peers.All(peer => File.Exists(Path.Combine(dir, peer + ".id"))), "peer authentication");
        if (string.IsNullOrEmpty(AuthenticationService.Instance.PlayerId) ||
            peers.Select(peer => File.ReadAllText(Path.Combine(dir, peer + ".id"))).Distinct().Count() != peers.Length)
            throw new InvalidOperationException("Expected distinct authenticated players.");
#endif

        // The server processes the menu action from each team and replicates the notice to every client.
        game.행동고르기(3);
        await Until(() =>
        {
            var teams = Field<전장상태>(game, "상태").진영들;
            return humanTeams.All(playerTeam => teams[playerTeam].알림 == "주민을 선택하고 아군 훈련소로 보내세요.");
        }, "server-processed commands and replicated responses from every faction");
        if (aiTeams.Length > 0)
            await Until(() =>
            {
                var current = Field<전장상태>(game, "상태");
                return aiTeams.All(aiTeam => current.대상들.Any(unit => unit is { 생존: true, 종류: 대상종류.주민 }
                    && unit.팀 == aiTeam && unit.채집터 >= 0));
            }, "each AI faction gives its own gathering orders");
        Publish(Path.Combine(dir, role + ".received"), "ok");
        await Until(() => peers.All(peer => File.Exists(Path.Combine(dir, peer + ".received"))), "peer observation");
        SceneManager.LoadScene("Title");
        await Until(() => UnityEngine.Object.FindFirstObjectByType<타이틀화면>() != null, "return to title");
    }

    static string ServerCode(string log, int round)
    {
        if (!File.Exists(log)) return null;
        using var stream = new FileStream(log, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var reader = new StreamReader(stream);
        const string prefix = "[DivineWar] JOIN_CODE=";
        int found = 0;
        while (reader.ReadLine() is string line)
        {
            int index = line.IndexOf(prefix, StringComparison.Ordinal);
            if (index < 0 || ++found != round) continue;
            string code = line.Substring(index + prefix.Length).Trim();
            return code.Length > 0 ? code : null;
        }
        return null;
    }

    static T Field<T>(object target, string name) =>
        (T)target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(target);

    static async Task ReadyButton(타이틀화면 title)
    {
        var ready = Field<VisualElement>(title, "타이틀루트").Q<UnityEngine.UIElements.Button>("room-ready");
        await Until(() => Field<int>(title, "방내팀") >= 0 && ready.enabledInHierarchy, "enable ready button", title);
        typeof(타이틀화면).GetMethod("준비전환", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(title, null);
    }

    static async Task Until(Func<bool> ready, string step, 타이틀화면 title = null)
    {
        float start = Time.realtimeSinceStartup;
        while (!ready())
        {
            if (Time.realtimeSinceStartup - start > 50)
            {
                string status = title ? Field<TMP_Text>(title, "방상태").text : "";
                throw new TimeoutException($"{step}: {status}");
            }
            await Task.Delay(50);
        }
    }

    static void Publish(string path, string value)
    {
        File.WriteAllText(path + ".tmp", value);
        File.Move(path + ".tmp", path);
    }
}
#endif
