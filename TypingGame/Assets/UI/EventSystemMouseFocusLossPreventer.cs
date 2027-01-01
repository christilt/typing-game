using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class EventSystemMouseFocusLossPreventer : Singleton<EventSystemMouseFocusLossPreventer>
{
    private GameObject _lastSelectedObject;

    private void Update()
    {
        var eventSystem = EventSystem.current;
        if (eventSystem == null)
            return;

        // Similar to https://gamedev.stackexchange.com/a/188291
        // TODO: This is a little slow - could consider using Input system to detect mouse clicks instead?
        if (eventSystem.currentSelectedGameObject != null)
        {
            if (eventSystem.currentSelectedGameObject.activeInHierarchy)
                _lastSelectedObject = eventSystem.currentSelectedGameObject;
            return;
        }

        // Mouse.current is null when no mouse is present or when the application is unfocused and
        // the Input System has disabled background devices; nothing to do in that case.
        var mouse = Mouse.current;
        if (mouse == null
            || !(mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame)
            || _lastSelectedObject == null 
            || !_lastSelectedObject.activeInHierarchy)
            return;

        var pages = _lastSelectedObject.GetComponentsInParent<MenuPage>(includeInactive: true);
        if (System.Array.Exists(pages, p => p.IsDisabling))
            return;

        var selectable = _lastSelectedObject.GetComponent<Selectable>();
        if (selectable == null || !selectable.IsInteractable())
            return;

        Debug.Log($"Focus lost due to mouse - returning focus to last selected object {_lastSelectedObject.name}");

        eventSystem.SetSelectedGameObject(_lastSelectedObject);
    }
}