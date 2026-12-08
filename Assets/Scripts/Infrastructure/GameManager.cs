using System;
using Game.Cave;
using Game.Input;
using Game.Player;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.Infrastructure
{
    public enum RunState { Generating, Collecting, Returning, Dead, Won, StartupFailed, Reloading }

    [DefaultExecutionOrder(-100)]
    public sealed class GameManager : MonoBehaviour
    {
        [SerializeField] private CaveGenerator _cave;
        [SerializeField] private PlayerAvatar _playerPrefab;
        [SerializeField] private SpawnPoint _spawnPrefab;
        [SerializeField, Min(1)] private int _quota = 100;
        [SerializeField] private int _seed = 1;
        [SerializeField] private bool _randomSeed;
        [SerializeField, Min(0.1f)] private float _scanStep = 4f;
        [SerializeField, Min(0.01f)] private float _dropHeight = 0.75f;

        private PlayerHealth _health;
        private SpawnPoint _spawn;
        private OreRewardManager _rewards;
        private InputService _input;
        private bool _returnQueued;
        private float? _previousTimeScale;

        public RunState State { get; private set; }
        public int RunSeed { get; private set; }
        public int Earned { get; private set; }
        public int Quota => _quota;
        internal SpawnPoint Rift => _spawn;
        public event Action Changed;

        private void Awake() => ServiceLocator.Register(this);

        private void Start()
        {
            RunSeed = _randomSeed ? BitConverter.ToInt32(Guid.NewGuid().ToByteArray(), 0) : _seed;
            ServiceLocator.Get<MoneyManager>().ResetForRun();
            _rewards = ServiceLocator.Get<OreRewardManager>();
            _input = ServiceLocator.Get<IInputService>() as InputService;
            if (ServiceLocator.TryGet<ParasiteManager>(out var parasites))
                parasites.ConfigureSeed(RunSeed);

            _cave.Build(RunSeed);
            if (!ServiceLocator.TryGet<CaveVisualizer>(out var view) ||
                _rewards.CountAvailable(_cave.ChunkManager, view.AirThreshold) < Quota ||
                !PlayerSpawnFinder.TryFind(_cave, view, _playerPrefab.Capsule, _scanStep, _dropHeight,
                    out Vector3 floor, out Vector3 drop))
            {
                SetState(RunState.StartupFailed);
                return;
            }

            _spawn = Instantiate(_spawnPrefab, floor, Quaternion.identity);
            _spawn.PlayerReturned += QueueReturn;
            var player = Instantiate(_playerPrefab, drop, Quaternion.identity);
            _health = player.Health;
            _health.Died += OnDied;
            _rewards.OreEarned += OnOreEarned;
            SetState(RunState.Collecting);
        }

        private bool IsPlaying => State == RunState.Collecting || State == RunState.Returning;

        private void OnOreEarned(int amount)
        {
            if (!IsPlaying)
                return;

            Earned += amount;
            SetState(Earned >= Quota ? RunState.Returning : RunState.Collecting);
        }

        private void QueueReturn() => _returnQueued = State == RunState.Returning;

        private void LateUpdate()
        {
            if (!_returnQueued)
                return;

            _returnQueued = false;
            if (State == RunState.Returning && _health.CurrentHealth > 0)
                Finish(RunState.Won);
        }

        private void OnDied()
        {
            if (IsPlaying)
                Finish(RunState.Dead);
        }

        private void Finish(RunState outcome)
        {
            _health.GetComponentInChildren<MineGun>().enabled = false;
            _input?.SetGameplayEnabled(false);
            _previousTimeScale = Time.timeScale;
            Time.timeScale = 0;
            SetState(outcome);
        }

        private void SetState(RunState state)
        {
            State = state;
            Changed?.Invoke();
        }

        public void ReloadScene()
        {
            if (State != RunState.Dead && State != RunState.Won && State != RunState.StartupFailed)
                return;

            SetState(RunState.Reloading);
            SceneManager.LoadSceneAsync(gameObject.scene.buildIndex);
        }

        private void RestoreGameplay()
        {
            if (!_previousTimeScale.HasValue)
                return;

            Time.timeScale = _previousTimeScale.Value;
            _previousTimeScale = null;
            _input?.SetGameplayEnabled(true);
        }

        private void OnDestroy()
        {
            ServiceLocator.Unregister(this);
            if (_health)
                _health.Died -= OnDied;
            if (_spawn)
                _spawn.PlayerReturned -= QueueReturn;
            if (_rewards)
                _rewards.OreEarned -= OnOreEarned;
            RestoreGameplay();
        }
    }
}
