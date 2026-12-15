using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerHotbarInput : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private PlayerHotbar hotbar;

    [Header("Settings")]
    [SerializeField] private bool useNumberKeys = true;
    [SerializeField] private bool useMouseWheel = true;
    [SerializeField] private bool invertMouseWheel;
    [SerializeField] private bool requireLockedCursor = true;

    private const float ScrollThreshold = 0.01f;

    private void Awake()
    {
        if (hotbar == null)
            hotbar = GetComponent<PlayerHotbar>();

        if (hotbar == null)
        {
            Debug.LogError("[PlayerHotbarInput] Не найден PlayerHotbar.", this);
            enabled = false;
        }
    }

    private void Update()
    {
        if (requireLockedCursor && Cursor.lockState != CursorLockMode.Locked)
            return;

        if (useNumberKeys)
            HandleNumberKeys();

        if (useMouseWheel)
            HandleMouseWheel();
    }

    private void HandleNumberKeys()
    {
        Keyboard keyboard = Keyboard.current;

        if (keyboard == null)
            return;

        int count = Mathf.Min(hotbar.SlotCount, 9);

        for (int i = 0; i < count; i++)
        {
            Key key = (Key)((int)Key.Digit1 + i);

            if (keyboard[key].wasPressedThisFrame)
            {
                hotbar.SelectSlot(i);
                return;
            }
        }
    }

    private void HandleMouseWheel()
    {
        Mouse mouse = Mouse.current;

        if (mouse == null)
            return;

        float scroll = mouse.scroll.ReadValue().y;

        if (Mathf.Abs(scroll) < ScrollThreshold)
            return;

        bool next = scroll < 0f;

        if (invertMouseWheel)
            next = !next;

        if (next)
            hotbar.SelectNext();
        else
            hotbar.SelectPrevious();
    }
}