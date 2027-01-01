using DG.Tweening;
using System;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class MenuPage : MonoBehaviour
{
    [SerializeField] protected MenuPage _nextPage;
    [SerializeField] protected bool _skipTransitionOnFirstEnable;

    protected MenuPage _previousPage;
    protected Selectable[] _orderedSelectables;
    protected Selectable _firstSelectable;
    protected Button _firstButton;
    protected int _enableCount;
    protected bool _areConditionalButtonsSet;
    protected bool _isDisabling;

    public bool IsDisabling => _isDisabling;

    protected Transitioner _optionalTransitioner;

    protected MenuLevelConditionalButton[] _menuLevelConditionalButtons;

    protected void Awake()
    {
        _optionalTransitioner = GetComponent<Transitioner>();

        _menuLevelConditionalButtons = GetComponentsInChildren<MenuLevelConditionalButton>(includeInactive: true);
    }

    protected void Start()
    {
        // TODO: Do this in a manager with states
        SceneHider.Instance.StartOfSceneFadeIn();

        GameSettingsManager.Instance.OnDifficultyChanged += HandleDifficultyChanged;
    }

    protected virtual void OnEnable()
    {
        var isFirstEnable = _enableCount == 0;
        _enableCount++;
        _isDisabling = false;

        if (!_areConditionalButtonsSet)
        {
            foreach(var button in _menuLevelConditionalButtons)
            {
                var progress = SaveDataManager.Instance.LoadGameProgress();
                button.MaybeSetInteractable(progress);
            }
            _areConditionalButtonsSet = true;
        }

        _orderedSelectables = GetOrderedSeletables();
        _firstSelectable = _orderedSelectables.FirstOrDefault();
        _firstButton = _orderedSelectables.OfType<Button>().FirstOrDefault();

        if (_optionalTransitioner != null && (!isFirstEnable  || !_skipTransitionOnFirstEnable))
        {
            var tween = isFirstEnable
                ? _optionalTransitioner.TransitionIn()
                : _optionalTransitioner.TransitionInRepeated();

            tween.OnComplete(() => SelectFirstSelectableOrButton(isFirstEnable));
        }
        else
        {
            SelectFirstSelectableOrButton(isFirstEnable);
        }
    }

    protected void OnDisable()
    {
        _isDisabling = false;
    }

    protected void OnDestroy()
    {
        if (GameSettingsManager.Instance != null)
        {
            GameSettingsManager.Instance.OnDifficultyChanged -= HandleDifficultyChanged;
        }
    }

    protected void SelectFirstSelectableOrButton(bool isFirstEnable)
    {
        if (!isActiveAndEnabled || _isDisabling)
            return;

        // A child page or the player may already have made a valid selection while this
        // page was transitioning in. Never override it with a delayed callback.
        var current = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
        if (current != null
            && current.activeInHierarchy
            && current.transform.IsChildOf(transform)
            && !IsUnderDisablingPage(current.transform))
        {
            var currentSelectable = current.GetComponent<Selectable>();
            if (currentSelectable != null && currentSelectable.IsInteractable())
                return;
        }

        var ordered = GetOrderedSeletables();
        var target = isFirstEnable
            ? ordered.FirstOrDefault()
            : ordered.OfType<Button>().FirstOrDefault();

        if (target != null && target.gameObject.activeInHierarchy && target.IsInteractable())
            target.Select();
    }

    public void OpenNext(MenuPage page)
    {
        if (_isDisabling)
            return;

        if (page == null)
        {
            Debug.LogError("Page to open is null");
            return;
        }

        SoundManager.Instance?.PlayMenuMove();
        _nextPage = page;

        _nextPage.OpenFromPrevious(this);
    }

    public void OpenNext() => OpenNext(_nextPage);

    public void OpenPrevious()
    {
        if (_isDisabling)
            return;

        if (_previousPage == null)
        {
            Debug.LogError("Page to open is null");
            return;
        }

        SoundManager.Instance?.PlayMenuBack();
        _previousPage.OpenFromNext();
    }

    public Tween Disable()
    {
        _isDisabling = true;

        var eventSystem = EventSystem.current;
        if (eventSystem != null
            && eventSystem.currentSelectedGameObject != null
            && eventSystem.currentSelectedGameObject.transform.IsChildOf(transform))
        {
            eventSystem.SetSelectedGameObject(null);
        }

        if (_optionalTransitioner != null)
        {
            return _optionalTransitioner
                .TransitionOut()
                .OnComplete(() =>
                {
                    if (_isDisabling)
                        gameObject.SetActive(false);
                });
        }
        else
        {
            gameObject.SetActive(false);

            return DOTween.Sequence();
        }
    }

    protected void OpenFromPrevious(MenuPage previous)
    {
        if (_previousPage == null)
            _previousPage = previous;

        DOTween.Sequence()
            .Append(_previousPage.Disable())
            .OnComplete(() => gameObject.SetActive(true))
            .SetUpdate(true);
    }

    protected void OpenFromNext()
    {
        DOTween.Sequence()
            .Append(_nextPage.Disable())
            .OnComplete(() => gameObject.SetActive(true))
            .SetUpdate(true);
    }

    protected Selectable[] GetOrderedSeletables()
    {
        return GetComponentsInChildren<Selectable>()
            .Where(b => b.IsInteractable() && !IsUnderDisablingPage(b.transform))
            .OrderByDescending(b => b.transform.position.y) // top to bottom
            .ThenBy(b => MathF.Abs(b.transform.position.x)) // middle to sides
            .ToArray();
    }

    protected bool IsUnderDisablingPage(Transform target)
    {
        var pages = target.GetComponentsInParent<MenuPage>(includeInactive: true);
        return pages.Any(p => p.IsDisabling);
    }

    protected void HandleDifficultyChanged(DifficultySO difficultySO)
    {
        _areConditionalButtonsSet = false;

        _orderedSelectables = null;
        _firstSelectable = null;
        _firstButton = null;
    }
}
