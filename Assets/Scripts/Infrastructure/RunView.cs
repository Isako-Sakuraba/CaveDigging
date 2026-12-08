using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Game.Infrastructure
{
    public sealed class RunView : MonoBehaviour
    {
        [SerializeField] private GameManager _game;
        [SerializeField] private Button _win;
        [SerializeField] private Button _death;
        [SerializeField] private Button _startupError;

        private void OnEnable()
        {
            _game.Changed += Render;
            _win.onClick.AddListener(_game.ReloadScene);
            _death.onClick.AddListener(_game.ReloadScene);
            _startupError.onClick.AddListener(_game.ReloadScene);
            Render();
        }

        private void OnDisable()
        {
            _game.Changed -= Render;
            _win.onClick.RemoveListener(_game.ReloadScene);
            _death.onClick.RemoveListener(_game.ReloadScene);
            _startupError.onClick.RemoveListener(_game.ReloadScene);
        }

        private void Render()
        {
            var state = _game.State;
            var button = state switch
            {
                RunState.Won => _win,
                RunState.Dead => _death,
                RunState.StartupFailed => _startupError,
                _ => null
            };

            if (state == RunState.Reloading)
            {
                _win.interactable = _death.interactable = _startupError.interactable = false;
                return;
            }

            _win.transform.root.gameObject.SetActive(button == _win);
            _death.transform.root.gameObject.SetActive(button == _death);
            _startupError.transform.root.gameObject.SetActive(button == _startupError);
            if (button && EventSystem.current)
                EventSystem.current.SetSelectedGameObject(button.gameObject);
        }
    }
}
