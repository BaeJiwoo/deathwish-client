using System.Globalization;
using DeathWish.Protocol;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace DeathWish.Client
{
    /// <summary>Owns the title, matchmaking and in-game menu flow on the Unity main thread.</summary>
    public sealed class MatchMenu : MonoBehaviour
    {
        private enum Page { Title, CharacterSelect, Joining, Playing, Result, Pause, Options, Switching }
        private const string TITLE_SCENE = "MainMenu";
        private const string GAME_SCENE = "SyncTestScene";
        private const string VOLUME_KEY = "DeathWish.Audio.Volume";
        private const string CAMERA_KEY = "DeathWish.Camera.";
        private static CharacterId _selectedCharacter;
        private CharacterId _candidate;
        private MenuBobStage _stage;
        private static bool _matchRequested;
        private static bool _teamMode;
        [SerializeField] private GameObject _resultPage;
        [SerializeField] private Text _joiningHeading, _joiningHint, _resultHeading, _resultScore;
        private TeamMatchState _displayedTeamState;
        private static string _returnMessage;

        [SerializeField] private SyncTestClient _client;
        private Page _page;
        [System.Serializable]
        private struct CharacterOption
        {
            public CharacterId Id;
            public Button Button;
            public Text Label;
        }

        [SerializeField] private GameObject _titlePage, _characterPage, _joiningPage, _pausePage, _optionsPage, _notice;
        [SerializeField] private Text _nameplate, _noticeText;
        [SerializeField] private CharacterOption[] _choices;
        [SerializeField] private Button _play, _resume, _volumeDown;
        private Font _menuFont;
        private bool _startedMatch;
        [SerializeField] private InputField _host, _port, _side, _height, _distance;
        [SerializeField] private Text _volumeText, _validation;
        private int _volume;
        private bool _firstPerson;
        [SerializeField] private Button _thirdPersonButton, _firstPersonButton;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSession()
        {
            _matchRequested = false;
            _teamMode = false;
            _selectedCharacter = CharacterId.Bob;
            _returnMessage = null;
        }

        private void Start()
        {
            AudioListener.volume = Mathf.Clamp01(PlayerPrefs.GetFloat(VOLUME_KEY, 1f));
            if (_client != null && !_matchRequested)
            {
                SceneManager.LoadScene(TITLE_SCENE);
                return;
            }

            Font fallback = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _menuFont = MenuLayout.CreateTextFont();
            foreach (Text label in GetComponentsInChildren<Text>(true))
            {
                if (label.font == fallback)
                {
                    label.font = _menuFont;
                }
            }
            foreach (CharacterOption option in _choices)
            {
                var entry = CharacterAppearanceCatalog.Get(option.Id);
                option.Label.text = entry.DisplayName;
            }
            if (_client == null)
            {
                _stage = FindAnyObjectByType<MenuBobStage>();
                ShowTitle();
                return;
            }

            _matchRequested = false;
            _startedMatch = true;
            ShowJoining();
            _client.BeginMatch(ServerConnectionSettings.Host, ServerConnectionSettings.Port, _selectedCharacter, _teamMode);
        }

        private void ShowJoining()
        {
            SetPage(Page.Joining);
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        private void Update()
        {
            if (_page == Page.Switching) return;

            if (_startedMatch && !_client.IsMatchPending && !_client.IsMatchReady)
            {
                string detail = _client.MatchStatus;
                ReturnToTitle(string.IsNullOrWhiteSpace(detail) ? "서버와 연결할 수 없습니다." : detail);
                return;
            }
            TeamMatchState state = _startedMatch ? _client.TeamMatch : null;
            if (state != null && state != _displayedTeamState)
            {
                _displayedTeamState = state;
                if (state.Phase == MatchPhase.Finished)
                {
                    _resultHeading.text = state.Winner == MatchTeam.None ? "무승부" : state.Winner == _client.LocalTeam ? "승리" : "패배";
                    _resultScore.text = $"블루 {state.BlueScore}   :   {state.RedScore} 레드";
                    if (_page != Page.Result)
                    {
                        _client.PauseInput();
                        SetPage(Page.Result);
                        FreeCursor();
                    }
                }
                else if (state.Phase == MatchPhase.Waiting || state.Phase == MatchPhase.Countdown)
                {
                    int count = 0;
                    foreach (long id in state.Slots)
                    {
                        if (id > 0) count++;
                    }
                    _joiningHeading.text = state.Phase == MatchPhase.Waiting ? $"팀원 대기  {count}/6" :
                        $"경기 시작  {Mathf.CeilToInt((state.DeadlineMicroseconds - state.NowMicroseconds) / 1_000_000f)}";
                    _joiningHint.text = _client.LocalTeam == MatchTeam.Blue ? "블루 팀" : "레드 팀";
                }
            }
            if (_page == Page.Joining && _client.IsMatchReady && (!_teamMode || state?.Phase == MatchPhase.Playing))
            {
                Resume();
            }
            if (!Input.GetKeyDown(KeyCode.Escape)) return;
            switch (_page)
            {
                case Page.CharacterSelect:
                    ShowTitle();
                    break;
                case Page.Playing:
                case Page.Joining:
                    ShowPause();
                    break;
                case Page.Options:
                    CloseOptions();
                    break;
                case Page.Pause:
                    Resume();
                    break;
            }
        }

        private void SetPage(Page page)
        {
            EventSystem.current?.SetSelectedGameObject(null);
            _page = page;
            _titlePage.SetActive(page == Page.Title);
            _characterPage.SetActive(page == Page.CharacterSelect);
            _joiningPage.SetActive(page == Page.Joining);
            _pausePage.SetActive(page == Page.Pause);
            _optionsPage.SetActive(page == Page.Options);
            _resultPage.SetActive(page == Page.Result);
        }

        public void ShowTitle()
        {
            SetPage(Page.Title);
            FreeCursor();
            _stage?.Preview(_selectedCharacter);
            _nameplate.text = CharacterAppearanceCatalog.Get(_selectedCharacter).DisplayName;
            _noticeText.text = _returnMessage ?? string.Empty;
            _notice.SetActive(!string.IsNullOrEmpty(_returnMessage));
            _play.Select();
        }

        public void OpenCharacterSelect() => SelectMode(false);
        public void OpenTeamSelect() => SelectMode(true);

        private void SelectMode(bool teamMode)
        {
            _teamMode = teamMode;
            SetPage(Page.CharacterSelect);
            SelectCharacter(_selectedCharacter);
        }

        public void ChooseCharacter(Button button)
        {
            foreach (CharacterOption option in _choices)
            {
                if (option.Button == button)
                {
                    SelectCharacter(option.Id);
                    return;
                }
            }
        }

        private void SelectCharacter(CharacterId id)
        {
            _candidate = id;
            _stage?.Preview(id);
            foreach (CharacterOption option in _choices)
            {
                bool selected = option.Id == id;
                ColorBlock colors = option.Button.colors;
                colors.normalColor = selected ? MenuLayout.Amber : MenuLayout.ButtonColor;
                option.Button.colors = colors;
                option.Label.color = selected ? MenuLayout.Slate : MenuLayout.White;
                if (selected) option.Button.Select();
            }
        }

        public void StartMatch()
        {
            if (_page != Page.CharacterSelect) return;
            _selectedCharacter = _candidate;
            _returnMessage = null;
            _matchRequested = true;
            _page = Page.Switching;
            SceneManager.LoadScene(GAME_SCENE);
        }

        private void ShowPause()
        {
            _client.PauseInput();
            SetPage(Page.Pause);
            FreeCursor();
            _resume.Select();
        }

        public void Resume()
        {
            if (!_client.IsMatchReady || (_teamMode && _client.TeamMatch?.Phase != MatchPhase.Playing))
            {
                ShowJoining();
                return;
            }
            SetPage(Page.Playing);
            _client.CaptureInput();
        }

        public void ShowOptions()
        {
            SetPage(Page.Options);
            FreeCursor();
            _volume = Mathf.RoundToInt(Mathf.Clamp01(AudioListener.volume) * 100);
            _volumeText.text = _volume + "%";
            SelectPerspective(PlayerPrefs.GetInt(ShoulderCameraSettings.FIRST_PERSON_PREF, 0) == 1);
            _host.text = ServerConnectionSettings.Host;
            _port.text = ServerConnectionSettings.Port.ToString();
            _side.text = CameraValue("SideMeters", 0.9f);
            _height.text = CameraValue("HeightMeters", 1.55f);
            _distance.text = CameraValue("DistanceMeters", 3.3f);
            _validation.text = string.Empty;
            _volumeDown.Select();
        }

        private static string CameraValue(string key, float initial) =>
            PlayerPrefs.GetFloat(CAMERA_KEY + key, initial).ToString("0.##", CultureInfo.InvariantCulture);

        public void LeaveMatch() => ReturnToTitle(null);

        public void ChangeVolume(int delta)
        {
            _volume = Mathf.Clamp(_volume + delta, 0, 100);
            _volumeText.text = _volume + "%";
        }

        public void SelectPerspective(bool firstPerson)
        {
            _firstPerson = firstPerson;
            SetPerspectiveButton(_firstPersonButton, firstPerson);
            SetPerspectiveButton(_thirdPersonButton, !firstPerson);
        }

        private static void SetPerspectiveButton(Button button, bool selected)
        {
            ColorBlock colors = button.colors;
            colors.disabledColor = MenuLayout.Cyan;
            button.colors = colors;
            button.interactable = !selected;
            button.GetComponentInChildren<Text>().color = selected ? MenuLayout.Slate : MenuLayout.White;
        }

        public void ApplyOptions()
        {
            string host = _host.text.Trim();
            if (System.Uri.CheckHostName(host) == System.UriHostNameType.Unknown ||
                !int.TryParse(_port.text, out int port) || port < 1 || port > 65535)
            {
                _validation.text = "서버 주소와 포트(1–65535)를 확인하세요.";
                return;
            }
            if (!ReadMeters(_side, 0f, 1.6f, out float side) ||
                !ReadMeters(_height, 0.6f, 2.3f, out float height) ||
                !ReadMeters(_distance, 1f, 5f, out float distance))
            {
                _validation.text = "측면 0–1.6 m  ·  높이 0.6–2.3 m  ·  거리 1–5 m";
                return;
            }
            ServerConnectionSettings.SetSessionEndpoint(host, port);
            AudioListener.volume = _volume / 100f;
            PlayerPrefs.SetFloat(VOLUME_KEY, AudioListener.volume);
            PlayerPrefs.SetFloat(CAMERA_KEY + "SideMeters", side);
            PlayerPrefs.SetFloat(CAMERA_KEY + "HeightMeters", height);
            PlayerPrefs.SetFloat(CAMERA_KEY + "DistanceMeters", distance);
            PlayerPrefs.SetInt(ShoulderCameraSettings.FIRST_PERSON_PREF, _firstPerson ? 1 : 0);
            PlayerPrefs.Save();
            _client?.ApplyCameraOptions();
            CloseOptions();
        }

        private static bool ReadMeters(InputField input, float min, float max, out float value) =>
            float.TryParse(input.text, NumberStyles.Float, CultureInfo.InvariantCulture, out value) &&
            value >= min && value <= max;

        public void CloseOptions()
        {
            if (_client == null) ShowTitle();
            else ShowPause();
        }

        private void ReturnToTitle(string message)
        {
            _page = Page.Switching;
            _startedMatch = false;
            _matchRequested = false;
            _returnMessage = message;
            _client?.Disconnect();
            FreeCursor();
            SceneManager.LoadScene(TITLE_SCENE);
        }

        public void QuitGame()
        {
            _page = Page.Switching;
            _client?.Disconnect();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private static void FreeCursor()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        private void OnDestroy()
        {
            if (_menuFont != null && _menuFont != Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"))
            {
                Destroy(_menuFont);
            }
        }
    }
}
