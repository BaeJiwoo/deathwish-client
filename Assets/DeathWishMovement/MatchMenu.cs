using System.Globalization;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace DeathWish.Client
{
    /// <summary>Owns the title, matchmaking and in-game menu flow on the Unity main thread.</summary>
    public sealed class MatchMenu : MonoBehaviour
    {
        private enum Page { Title, Joining, Playing, Pause, Options, Switching }
        private const string TITLE_SCENE = "MainMenu";
        private const string GAME_SCENE = "SyncTestScene";
        private const string HOST_KEY = "DeathWish.Match.Host";
        private const string PORT_KEY = "DeathWish.Match.Port";
        private const string VOLUME_KEY = "DeathWish.Audio.Volume";
        private const string CAMERA_KEY = "DeathWish.Camera.";
        private const int DEFAULT_PORT = 17779;
        private const float MARGIN = 56f;
        private static readonly Vector2 MiddleLeft = new Vector2(0f, 0.5f);
        private static bool _matchRequested;
        private static string _returnMessage;

        [SerializeField] private SyncTestClient _client;
        private Page _page;
        private MenuLayout _layout;
        private RectTransform _pageRoot;
        private bool _startedMatch;
        private InputField _host, _port, _side, _height, _distance;
        private Text _volumeText, _validation;
        private int _volume;
        private bool _firstPerson;
        private Button _thirdPersonButton, _firstPersonButton;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSession()
        {
            _matchRequested = false;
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

            _layout = new MenuLayout(transform);
            if (_client == null)
            {
                ShowTitle();
                return;
            }

            _matchRequested = false;
            _startedMatch = true;
            ShowJoining();
            _client.BeginMatch(PlayerPrefs.GetString(HOST_KEY, "127.0.0.1"), PlayerPrefs.GetInt(PORT_KEY, DEFAULT_PORT));
        }

        private void ShowJoining()
        {
            NewPage(Page.Joining);
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            RectTransform panel = Panel("매치 연결", 348, 94, -47);
            Caption(panel, "매치 연결 중…", 26, 24, 12, 302, 40, MenuLayout.White);
            Caption(panel, "Esc  ·  메뉴", 16, 24, 51, 302, 27, MenuLayout.Cyan);
        }

        private void Update()
        {
            if (_layout == null || _page == Page.Switching) return;

            if (_startedMatch && !_client.IsMatchPending && !_client.IsMatchReady)
            {
                string detail = _client.MatchStatus;
                ReturnToTitle(string.IsNullOrWhiteSpace(detail) ? "서버와 연결할 수 없습니다." : detail);
                return;
            }
            if (_page == Page.Joining && _client.IsMatchReady)
            {
                Resume();
            }
            if (!Input.GetKeyDown(KeyCode.Escape)) return;
            switch (_page)
            {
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

        private void NewPage(Page page)
        {
            _page = page;
            EventSystem.current?.SetSelectedGameObject(null);
            if (_pageRoot != null)
            {
                _pageRoot.gameObject.SetActive(false);
                Destroy(_pageRoot.gameObject);
            }
            _pageRoot = MenuLayout.Node(_layout.Root, page.ToString());
            MenuLayout.Stretch(_pageRoot);
        }

        private void ShowTitle()
        {
            NewPage(Page.Title);
            FreeCursor();
            var tint = MenuLayout.Surface(_pageRoot, "Title contrast", new Color32(9, 21, 37, 232),
                new Color32(13, 30, 44, 0));
            MenuLayout.Stretch(tint.rectTransform);
            tint.rectTransform.anchorMax = new Vector2(0.67f, 1f);

            Text title = _layout.Label(_pageRoot, "DEATHWISH", 68, MenuLayout.White, true);
            MenuLayout.Place(title.rectTransform, Vector2.up, MARGIN, 34, 540, 91);
            var stripe = MenuLayout.Surface(_pageRoot, "Title underline", MenuLayout.Amber, MenuLayout.Amber, 4);
            MenuLayout.Place(stripe.rectTransform, Vector2.up, MARGIN + 2, 128, 66, 5);

            var buttons = MenuLayout.Node(_pageRoot, "Main actions");
            MenuLayout.Place(buttons, MiddleLeft, MARGIN, -48, 340, 221);
            Button play = _layout.Button(buttons, "매치 시작", 0, 0, 335, 67, StartMatch, primary: true);
            _layout.Button(buttons, "옵션", 0, 78, 293, 54, ShowOptions);
            _layout.Button(buttons, "게임 종료", 0, 143, 293, 54, QuitGame);
            play.Select();

            var nameplate = MenuLayout.Surface(_pageRoot, "Character nameplate",
                new Color32(20, 36, 58, 205), new Color32(20, 36, 58, 232), 8);
            MenuLayout.Place(nameplate.rectTransform, Vector2.right, -207, -112, 155, 62);
            Text bob = _layout.Label(nameplate.transform, "BOB", 38, MenuLayout.White, true);
            bob.alignment = TextAnchor.MiddleRight;
            MenuLayout.Place(bob.rectTransform, Vector2.up, 12, 0, 119, 56);
            var mark = MenuLayout.Surface(nameplate.transform, "Bob underline", MenuLayout.Cyan, MenuLayout.Cyan, 3);
            MenuLayout.Place(mark.rectTransform, Vector2.up, 77, 55, 54, 3);

            if (!string.IsNullOrEmpty(_returnMessage))
            {
                var notice = MenuLayout.Surface(_pageRoot, "Connection result", MenuLayout.Slate, new Color32(20, 36, 58, 189), 4);
                MenuLayout.Place(notice.rectTransform, Vector2.zero, MARGIN, -94, 510, 66);
                Text text = Caption(notice.rectTransform, _returnMessage, 17, 17, 3, 478, 60, MenuLayout.White);
                text.resizeTextForBestFit = true;
                text.resizeTextMinSize = 14;
                text.resizeTextMaxSize = 17;
            }
        }

        private void StartMatch()
        {
            if (_page != Page.Title) return;
            _returnMessage = null;
            _matchRequested = true;
            _page = Page.Switching;
            SceneManager.LoadScene(GAME_SCENE);
        }

        private void ShowPause()
        {
            _client.PauseInput();
            NewPage(Page.Pause);
            FreeCursor();
            Dim();
            RectTransform panel = Panel("게임 메뉴", 410, 409, -204);
            Caption(panel, "게임 메뉴", 39, 25, 18, 350, 66, MenuLayout.White);
            Button resume = _layout.Button(panel, "계속하기", 25, 105, 360, 59, Resume, primary: true);
            _layout.Button(panel, "옵션", 25, 175, 360, 52, ShowOptions);
            _layout.Button(panel, "메인 화면으로", 25, 238, 360, 52, () => ReturnToTitle(null));
            _layout.Button(panel, "게임 종료", 25, 301, 360, 52, QuitGame);
            Caption(panel, "Esc  ·  계속하기", 15, 27, 364, 350, 27, MenuLayout.Cyan);
            resume.Select();
        }

        private void Resume()
        {
            if (!_client.IsMatchReady)
            {
                ShowJoining();
                return;
            }
            NewPage(Page.Playing);
            _client.CaptureInput();
        }

        private void ShowOptions()
        {
            NewPage(Page.Options);
            FreeCursor();
            Dim();
            RectTransform panel = Panel("옵션", 510, 635, -318);
            Caption(panel, "옵션", 39, 25, 14, 440, 58, MenuLayout.White);
            Caption(panel, "마스터 볼륨", 18, 27, 84, 165, 37, MenuLayout.White);
            _volume = Mathf.RoundToInt(Mathf.Clamp01(AudioListener.volume) * 100);
            Button volumeDown = _layout.Button(panel, "−", 275, 82, 42, 38, () => ChangeVolume(-10), compact: true);
            _volumeText = Caption(panel, _volume + "%", 20, 321, 82, 83, 38, MenuLayout.Cyan);
            _volumeText.alignment = TextAnchor.MiddleCenter;
            _layout.Button(panel, "+", 409, 82, 42, 38, () => ChangeVolume(10), compact: true);

            Caption(panel, "시점", 21, 26, 137, 450, 36, MenuLayout.White);
            _thirdPersonButton = _layout.Button(panel, "3인칭", 26, 179, 218, 42, () => SelectPerspective(false), compact: true);
            _firstPersonButton = _layout.Button(panel, "1인칭", 258, 179, 226, 42, () => SelectPerspective(true), compact: true);
            SelectPerspective(PlayerPrefs.GetInt(ShoulderCameraSettings.FIRST_PERSON_PREF, 0) == 1);

            Caption(panel, "접속할 서버", 21, 26, 235, 450, 36, MenuLayout.White);
            _host = _layout.Field(panel, "주소", 26, 277, 309, PlayerPrefs.GetString(HOST_KEY, "127.0.0.1"), 253);
            _port = _layout.Field(panel, "포트", 350, 277, 134, PlayerPrefs.GetInt(PORT_KEY, DEFAULT_PORT).ToString(), 5);
            _port.characterValidation = InputField.CharacterValidation.Integer;

            Caption(panel, "3인칭 어깨 카메라", 21, 26, 367, 450, 36, MenuLayout.White);
            _side = CameraField(panel, "측면 (m)", "SideMeters", 0.9f, 26);
            _height = CameraField(panel, "높이 (m)", "HeightMeters", 1.55f, 185);
            _distance = CameraField(panel, "거리 (m)", "DistanceMeters", 3.3f, 344);
            _validation = Caption(panel, "", 15, 26, 497, 455, 42, MenuLayout.Cyan);
            _layout.Button(panel, "적용", 26, 550, 210, 55, ApplyOptions, primary: true);
            _layout.Button(panel, "뒤로", 249, 550, 235, 55, CloseOptions);
            volumeDown.Select();
        }

        private InputField CameraField(Transform panel, string caption, string key, float initial, float x)
        {
            float value = PlayerPrefs.GetFloat(CAMERA_KEY + key, initial);
            InputField input = _layout.Field(panel, caption, x, 414, 140,
                value.ToString("0.##", CultureInfo.InvariantCulture), 6);
            input.characterValidation = InputField.CharacterValidation.Decimal;
            return input;
        }

        private void ChangeVolume(int delta)
        {
            _volume = Mathf.Clamp(_volume + delta, 0, 100);
            _volumeText.text = _volume + "%";
        }

        private void SelectPerspective(bool firstPerson)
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

        private void ApplyOptions()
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
            PlayerPrefs.SetString(HOST_KEY, host);
            PlayerPrefs.SetInt(PORT_KEY, port);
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

        private void CloseOptions()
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

        private void QuitGame()
        {
            _page = Page.Switching;
            _client?.Disconnect();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private Text Caption(Transform panel, string message, int size, float x, float y, float w, float h, Color color)
        {
            Text label = _layout.Label(panel, message, size, color);
            MenuLayout.Place(label.rectTransform, Vector2.up, x, y, w, h);
            return label;
        }

        private RectTransform Panel(string name, float width, float height, float y)
        {
            MenuSurface panel = MenuLayout.Surface(_pageRoot, name, new Color32(15, 28, 46, 250),
                new Color32(25, 44, 65, 243), 5);
            panel.raycastTarget = true;
            MenuLayout.Place(panel.rectTransform, MiddleLeft, MARGIN, y, width, height);
            var line = MenuLayout.Surface(panel.transform, "Accent", MenuLayout.Amber, MenuLayout.Cyan);
            MenuLayout.Place(line.rectTransform, Vector2.up, 5, 0, width - 5, 3);
            return panel.rectTransform;
        }

        private void Dim()
        {
            var dim = MenuLayout.Surface(_pageRoot, "Backdrop", new Color32(9, 19, 33, 181), new Color32(9, 19, 33, 100));
            MenuLayout.Stretch(dim.rectTransform);
            dim.raycastTarget = true;
        }

        private static void FreeCursor()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        private void OnDestroy()
        {
            _layout?.Dispose();
        }
    }
}
