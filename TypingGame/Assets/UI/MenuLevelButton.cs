using System;
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(MenuLevelConditionalButton))]
public class MenuLevelButton : MenuButton
{
    private MenuLevelConditionalButton _menuLevelConditionalButton;
    private Button _button;

    public event Action<LevelSettingsSO> OnLevelSubmit;

    protected virtual void Awake()
    {
        _menuLevelConditionalButton = GetComponent<MenuLevelConditionalButton>();
        _button = GetComponent<Button>();
        _button.onClick.AddListener(HandleClick);
    }

    private void OnDestroy()
    {
        if (_button != null)
        {
            _button.onClick.RemoveListener(HandleClick);
        }
    }

    private void HandleClick()
    {
        OnLevelSubmit?.Invoke(_menuLevelConditionalButton.LevelSettings);
    }
}
