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

        private SyncTestClient _client;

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

        private void OnHealthChanged(byte health)
        {
            SetHealth(health, GaitPlayer.MAX_HEALTH);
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
