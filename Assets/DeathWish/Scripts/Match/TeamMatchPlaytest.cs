#if DEATHWISH_TEAM_PLAYTEST
using System;
using System.Collections;
using DeathWish.Protocol;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace DeathWish.Client
{
    // Runs only in the dedicated playtest build when a loopback port is explicitly supplied.
    internal sealed class TeamMatchPlaytest : MonoBehaviour
    {
        private const int TIMEOUT_SECONDS = 400;
        private int _port;
        private string _output;
        private bool _enteredGame;
        private bool _playing;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void StartRequestedTest()
        {
            string[] args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-team-playtest");
            if (i < 0 || i + 2 >= args.Length || !int.TryParse(args[i + 1], out int port))
            {
                return;
            }
            var runner = new GameObject("Team match playtest").AddComponent<TeamMatchPlaytest>();
            DontDestroyOnLoad(runner.gameObject);
            runner._port = port;
            runner._output = args[i + 2];
            Application.runInBackground = true;
        }

        private IEnumerator Start()
        {
            float deadline = Time.realtimeSinceStartup + TIMEOUT_SECONDS;
            yield return null;
            ServerConnectionSettings.SetSessionEndpoint("127.0.0.1", _port);
            Click("Team Match");
            Click("Confirm");
            while (Time.realtimeSinceStartup < deadline)
            {
                yield return null;
                var client = FindAnyObjectByType<SyncTestClient>();
                TeamMatchState state = client != null ? client.TeamMatch : null;
                if (state == null)
                {
                    continue;
                }
                if (!_enteredGame)
                {
                    Debug.Log($"Team playtest joined {state.MatchId} as {client.LocalTeam}");
                    _enteredGame = true;
                }
                if (!_playing && state.Phase == MatchPhase.Playing && GameObject.Find("Team score and clock") != null)
                {
                    _playing = true;
                    yield return new WaitForEndOfFrame();
                    ScreenCapture.CaptureScreenshot(_output + "-hud.png");
                    Debug.Log("Team playtest HUD " + GameObject.Find("Team score and clock").GetComponent<Text>().text);
                }
                if (state.Phase != MatchPhase.Finished)
                {
                    continue;
                }
                yield return null;
                GameObject result = GameObject.Find("Result panel");
                string expected = state.Winner == MatchTeam.None ? "무승부" : client.LocalTeam == state.Winner ? "승리" : "패배";
                if (!_playing || result == null || result.transform.Find("Heading").GetComponent<Text>().text != expected ||
                    result.transform.Find("Hint").GetComponent<Text>().text != $"블루 {state.BlueScore}   :   {state.RedScore} 레드")
                {
                    break;
                }
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(_output + "-result.png");
                yield return new WaitForSecondsRealtime(0.5f);
                string summary = $"match={state.MatchId} team={client.LocalTeam} score={state.BlueScore}-{state.RedScore} winner={state.Winner}";
                Click("Leave");
                float returnDeadline = Time.realtimeSinceStartup + 10f;
                while (SceneManager.GetActiveScene().name != "MainMenu" && Time.realtimeSinceStartup < returnDeadline)
                {
                    yield return null;
                }
                if (SceneManager.GetActiveScene().name != "MainMenu")
                {
                    break;
                }
                Debug.Log("PASS team playtest " + summary);
                Application.Quit(0);
                yield break;
            }
            Debug.LogError("Team playtest failed to complete menu, HUD, result and return");
            Application.Quit(1);
        }

        private static void Click(string objectName)
        {
            GameObject.Find(objectName).GetComponent<Button>().onClick.Invoke();
        }
    }
}
#endif
