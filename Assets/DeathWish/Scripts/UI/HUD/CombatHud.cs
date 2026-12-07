using DeathWish.Protocol;
using UnityEngine;
using UnityEngine.UI;

namespace DeathWish.Client
{
    [DisallowMultipleComponent]
    public sealed class CombatHud : MonoBehaviour
    {
        [SerializeField] private Image _healthFill;
        [SerializeField] private Text _healthValue;
        [SerializeField] private Text _healthMaximum;
        [SerializeField] private Text _killsValue;
        [SerializeField] private Text _deathsValue;
        [SerializeField] private Text _assistsValue;

        private static readonly Color32 LowHealthColor = new Color32(255, 174, 70, 255);
        private static readonly Color32 HealthyColor = new Color32(245, 249, 255, 255);

        [SerializeField] private GameObject _skillPanel;
        [SerializeField] private Text _skillName;
        [SerializeField] private Text _skillStatus;
        [SerializeField] private Image _skillFill;
        private SkillHudState _displayedSkill;
        private Font _skillFont;
        [SerializeField] private Text _overview;
        [SerializeField] private Text _teamScore;
        [SerializeField] private Text[] _teamLabels;
        private TeamMatchState _shownMatch;
        private SyncTestClient _client;

        private void LateUpdate()
        {
            if (_overview != null)
            {
                bool show = _client != null && _client.IsMatchReady && Input.GetKey(KeyCode.Tab);
                _overview.transform.parent.gameObject.SetActive(show);
                if (show)
                {
                    _overview.text = _client.GetMatchOverview();
                }
            }
            TeamMatchState state = _client != null ? _client.TeamMatch : null;
            bool playing = state?.Phase == MatchPhase.Playing;
            if (_teamScore == null || _teamLabels == null)
            {
                return;
            }
            bool changed = state != _shownMatch;
            if (changed)
            {
                _shownMatch = state;
                _teamScore.transform.parent.gameObject.SetActive(playing);
                if (playing)
                {
                    int remaining = Mathf.Max(0, Mathf.CeilToInt((state.DeadlineMicroseconds - state.NowMicroseconds) / 1_000_000f));
                    _teamScore.text = $"BLUE  {state.BlueScore}     {remaining / 60}:{remaining % 60:00}     {state.RedScore}  RED";
                }
            }
            for (int i = 0; i < _teamLabels.Length; i++)
            {
                Text label = _teamLabels[i];
                Vector3 point = default;
                bool visible = playing && _client.TryGetTeamLabel(state.Slots[i], out point);
                if (visible)
                {
                    if (changed || !label.transform.parent.gameObject.activeSelf)
                    {
                        bool ally = state.TeamOf(state.Slots[i]) == _client.LocalTeam;
                        label.color = ally ? MenuLayout.Cyan : new Color32(255, 130, 130, 255);
                        label.text = (ally ? "ALLY  " : "ENEMY  ") + state.Slots[i];
                    }
                    label.transform.parent.position = new Vector3(point.x, point.y, 0);
                }
                if (label.transform.parent.gameObject.activeSelf != visible)
                {
                    label.transform.parent.gameObject.SetActive(visible);
                }
            }
        }

        private void Awake()
        {
            if (_skillPanel == null)
            {
                return;
            }
            _skillPanel.SetActive(false);
        }

        private void OnDestroy()
        {
            if (_skillFont != null && _skillFont != Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"))
            {
                Destroy(_skillFont);
            }
        }

        /// <summary>Displays an explicitly supplied skill state on the Unity main thread.</summary>
        public void SetSkillState(SkillHudState state)
        {
            if (_skillPanel == null || _displayedSkill == state)
            {
                return;
            }
            bool changedSkill = _displayedSkill == null || state == null ||
                _displayedSkill.Character != state.Character || _displayedSkill.Skill != state.Skill;
            _displayedSkill = state;
            _skillPanel.SetActive(state != null);
            if (state == null)
            {
                return;
            }
            if (_skillFont == null)
            {
                _skillFont = MenuLayout.CreateTextFont();
                _skillName.font = _skillStatus.font = _skillFont;
            }
            if (changedSkill)
            {
                _skillName.text = state.Skill switch
                {
                    SkillId.Barrier => "방벽",
                    SkillId.Dash => "강화 대시",
                    SkillId.Recover => "자가 회복",
                    _ => string.Empty
                };
                _skillFill.color = Color.Lerp(CharacterAppearanceCatalog.Get(state.Character).Tint, Color.white, 0.25f);
            }
            _skillStatus.text = state.Availability switch
            {
                SkillAvailability.CoolingDown => $"{state.RemainingTenths / 10}.{state.RemainingTenths % 10}초",
                SkillAvailability.Eliminated => "부활 대기",
                SkillAvailability.FullHealth => "체력 가득",
                SkillAvailability.Crouched => "일어서야 사용 가능",
                _ => "사용 가능"
            };
            bool ready = state.Availability == SkillAvailability.Ready;
            _skillStatus.color = ready ? MenuLayout.Cyan : HealthyColor;
            _skillFill.fillAmount = state.TotalTenths > 0
                ? 1f - (float)state.RemainingTenths / state.TotalTenths : ready ? 1f : 0f;
        }

        private void OnEnable()
        {
            _client = FindAnyObjectByType<SyncTestClient>();
            if (_client != null)
            {
                _client.LocalHealthChanged += OnHealthChanged;
                _client.LocalScoreChanged += OnScoreChanged;
                OnHealthChanged(_client.LocalHealth);
                OnScoreChanged(_client.LocalScore);
            }
        }

        private void OnDisable()
        {
            if (_client != null)
            {
                _client.LocalHealthChanged -= OnHealthChanged;
                _client.LocalScoreChanged -= OnScoreChanged;
            }
        }

        private void OnHealthChanged(ushort health)
        {
            SetHealth(health, _client.LocalMaxHealth);
        }

        private void OnScoreChanged(CombatScore score)
        {
            SetKda(score.Kills, score.Deaths, score.Assists);
        }

        /// <summary>Update the local HUD on the Unity main thread, including while hidden.</summary>
        public void SetHealth(int current, int maximum)
        {
            maximum = Mathf.Max(0, maximum);
            current = Mathf.Clamp(current, 0, maximum);
            float fraction = maximum > 0 ? (float)current / maximum : 0f;
            _healthFill.fillAmount = fraction;
            _healthFill.color = fraction <= 0.25f ? LowHealthColor : HealthyColor;
            _healthValue.text = current.ToString();
            if (_healthMaximum != null)
            {
                _healthMaximum.text = $"/ {maximum} HP";
            }
        }

        /// <summary>Display the three confirmed match totals on the Unity main thread.</summary>
        public void SetKda(int kills, int deaths, int assists)
        {
            _killsValue.text = Mathf.Max(0, kills).ToString();
            _deathsValue.text = Mathf.Max(0, deaths).ToString();
            _assistsValue.text = Mathf.Max(0, assists).ToString();
        }
    }
}
