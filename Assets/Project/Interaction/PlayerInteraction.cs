using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Ищет объект для взаимодействия по лучу из центра камеры,
/// управляет подсказкой и обрабатывает нажатие клавиши взаимодействия.
/// Вешается на корневой объект Player (рядом с PlayerController).
/// </summary>
public class PlayerInteraction : MonoBehaviour
{
    private const int HitBufferSize = 16;

    [Header("References")]
    [Tooltip("Камера игрока. Луч идёт из её центра. Если не задана, будет найдена среди дочерних Camera.")]
    [SerializeField] private Transform playerCamera;

    [Tooltip("Подсказка на экране. Если не задана, будет найден InteractionUI на сцене.")]
    [SerializeField] private InteractionUI interactionUI;

    [Tooltip("Объекты внутри этой иерархии игнорируются лучом (тело игрока). " +
             "Если не задан, используется сам объект с этим компонентом.")]
    [SerializeField] private Transform ignoreRoot;

    [Header("Raycast")]
    [Tooltip("Максимальная дистанция взаимодействия, метры.")]
    [SerializeField, Min(0.1f)] private float interactionDistance = 3f;

    [Tooltip("Слои, которые видит луч. Всё, что не входит в маску, луч не загораживает.")]
    [SerializeField] private LayerMask interactionMask = ~0;

    [Tooltip("Учитывать ли триггер-коллайдеры. По умолчанию игнорируются.")]
    [SerializeField] private QueryTriggerInteraction triggerInteraction = QueryTriggerInteraction.Ignore;

    [Header("Input")]
    [Tooltip("Действие взаимодействия. По умолчанию клавиша E.")]
    [SerializeField]
    private InputAction interactAction =
        new InputAction("Interact", InputActionType.Button, "<Keyboard>/e");

    [Tooltip("Минимальная пауза между двумя взаимодействиями, секунды.")]
    [SerializeField, Min(0f)] private float interactionCooldown = 0.15f;

    [Tooltip("Взаимодействие работает только при захваченном курсоре " +
             "(после ESC в PlayerController курсор освобождается).")]
    [SerializeField] private bool requireLockedCursor = true;

    [Header("Prompt")]
    [Tooltip("Текст подсказки, если объект не вернул свой.")]
    [SerializeField] private string defaultActionText = "Взаимодействовать";

    [Header("Debug")]
    [SerializeField] private bool drawDebugRay;

    private readonly RaycastHit[] hitBuffer = new RaycastHit[HitBufferSize];

    // Кэш поиска IInteractable по коллайдеру, чтобы не искать компонент каждый кадр.
    private Collider cachedCollider;
    private IInteractable cachedInteractable;
    private Component cachedComponent;

    private IInteractable currentInteractable;
    private string keyLabel = "E";
    private float nextInteractTime;

    /// <summary>Объект, на который игрок смотрит и с которым может взаимодействовать (или null).</summary>
    public IInteractable CurrentInteractable => currentInteractable;

    private void Awake()
    {
        if (playerCamera == null)
        {
            Camera childCamera = GetComponentInChildren<Camera>();

            if (childCamera != null)
                playerCamera = childCamera.transform;
        }

        if (playerCamera == null)
            Debug.LogWarning("PlayerInteraction: не назначена камера игрока (Player Camera).", this);

        if (ignoreRoot == null)
            ignoreRoot = transform;

        if (interactionUI == null)
            interactionUI = FindAnyObjectByType<InteractionUI>();

        if (interactionUI == null)
            Debug.LogWarning("PlayerInteraction: InteractionUI не найден, подсказка показываться не будет.", this);
    }

    private void OnEnable()
    {
        interactAction.Enable();
        RefreshKeyLabel();
    }

    private void OnDisable()
    {
        interactAction.Disable();
        ClearTarget();
    }

    // LateUpdate, а не Update: PlayerController поворачивает и двигает камеру в Update,
    // поэтому луч должен выпускаться после него, из итогового положения камеры.
    private void LateUpdate()
    {
        if (playerCamera == null || !IsInteractionAllowed())
        {
            ClearTarget();
            return;
        }

        UpdateTarget();
        UpdatePrompt();
        HandleInput();
    }

    /// <summary>
    /// Обновляет название клавиши в подсказке (вызвать после смены биндинга).
    /// </summary>
    public void RefreshKeyLabel()
    {
        string label = interactAction.GetBindingDisplayString();
        keyLabel = string.IsNullOrEmpty(label) ? "E" : label;
    }

    private bool IsInteractionAllowed()
    {
        if (requireLockedCursor && Cursor.lockState != CursorLockMode.Locked)
            return false;

        return true;
    }

    private void UpdateTarget()
    {
        IInteractable candidate = null;

        Collider hitCollider = RaycastNearestCollider();

        if (hitCollider != null)
            candidate = ResolveInteractable(hitCollider);

        if (candidate != null && !candidate.CanInteract(gameObject))
            candidate = null;

        currentInteractable = candidate;
    }

    /// <summary>
    /// Ближайший коллайдер на пути луча, кроме тела самого игрока.
    /// Первый же посторонний коллайдер (например, стена) загораживает объекты за ним.
    /// </summary>
    private Collider RaycastNearestCollider()
    {
        Vector3 origin = playerCamera.position;
        Vector3 direction = playerCamera.forward;

        if (drawDebugRay)
            Debug.DrawRay(origin, direction * interactionDistance, Color.green);

        int count = Physics.RaycastNonAlloc(
            origin,
            direction,
            hitBuffer,
            interactionDistance,
            interactionMask,
            triggerInteraction
        );

        Collider nearest = null;
        float nearestDistance = float.MaxValue;

        for (int i = 0; i < count; i++)
        {
            Collider hit = hitBuffer[i].collider;

            if (hit == null ||
                hit.transform == ignoreRoot ||
                hit.transform.IsChildOf(ignoreRoot))
            {
                continue;
            }

            float distance = hitBuffer[i].distance;

            if (distance < nearestDistance)
            {
                nearestDistance = distance;
                nearest = hit;
            }
        }

        return nearest;
    }

    private IInteractable ResolveInteractable(Collider col)
    {
        bool destroyed = cachedInteractable != null && cachedComponent == null;

        if (col != cachedCollider || destroyed)
        {
            cachedCollider = col;
            cachedInteractable = col.GetComponentInParent<IInteractable>();
            cachedComponent = cachedInteractable as Component;
        }

        // Выключенный компонент = взаимодействие с объектом отключено.
        if (cachedComponent is Behaviour behaviour && !behaviour.enabled)
            return null;

        return cachedInteractable;
    }

    private void UpdatePrompt()
    {
        if (interactionUI == null)
            return;

        if (currentInteractable == null)
        {
            interactionUI.Hide();
            return;
        }

        string actionText = currentInteractable.GetInteractionText();

        if (string.IsNullOrEmpty(actionText))
            actionText = defaultActionText;

        interactionUI.Show(keyLabel, actionText);
    }

    private void HandleInput()
    {
        if (currentInteractable == null)
            return;

        // WasPressedThisFrame срабатывает один раз на нажатие:
        // удержание клавиши повторных вызовов не даёт.
        if (!interactAction.WasPressedThisFrame())
            return;

        if (Time.unscaledTime < nextInteractTime)
            return;

        nextInteractTime = Time.unscaledTime + interactionCooldown;

        IInteractable target = currentInteractable;
        target.Interact(gameObject);

        UpdateTarget();
        UpdatePrompt();
    }

    private void ClearTarget()
    {
        currentInteractable = null;
        cachedCollider = null;
        cachedInteractable = null;
        cachedComponent = null;

        if (interactionUI != null)
            interactionUI.Hide();
    }
}