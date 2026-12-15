using System;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// NEW HORIZON — контроллер игрока (CharacterController + Input System).
///
/// Архитектура:
///   1. Controls      — InputAction'ы, созданные в коде (без .inputactions-ассета).
///                      Привязаны ко ВСЕМ клавиатурам/мышам, а не к Keyboard.current.
///   2. InputFrame    — снимок ввода за кадр. Единственное место, где читается ввод.
///   3. Update()      — порядок: ввод -> курсор -> взгляд -> присед -> движение -> камера.
///                      Всё в Update. FixedUpdate не используется, поэтому конфликтов нет.
///   4. Focus-логика  — при потере/возврате фокуса и смене устройств ввод
///                      безопасно сбрасывается и пересоздаётся.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(CharacterController))]
public class PlayerController : MonoBehaviour
{
    // ------------------------------------------------------------------
    //  Inspector (имена старых полей сохранены, значения не потеряются)
    // ------------------------------------------------------------------

    [Header("Movement")]
    [SerializeField] private float walkSpeed = 4f;
    [SerializeField] private float sprintSpeed = 6f;
    [SerializeField] private float crouchSpeed = 2.5f;
    [SerializeField] private float jumpHeight = 1.5f;
    [Tooltip("Отрицательное число, м/с².")]
    [SerializeField] private float gravity = -20f;

    [Header("Acceleration")]
    [Tooltip("Разгон (единиц/сек²).")]
    [SerializeField, Min(0.1f)] private float acceleration = 14f;
    [Tooltip("Торможение, разворот, переход на более медленный режим (единиц/сек²).")]
    [SerializeField, Min(0.1f)] private float deceleration = 18f;
    [Tooltip("Доля управления в воздухе. 1 = как на земле.")]
    [SerializeField, Range(0f, 1f)] private float airControl = 0.5f;

    [Header("Ground / Slopes")]
    [Tooltip("Слои, которые считаются окружением (земля, стены, потолок).")]
    [SerializeField] private LayerMask environmentMask = ~0;
    [Tooltip("Прижимающая скорость к земле: не даёт 'отлипать' на спусках.")]
    [SerializeField, Min(0f)] private float groundStickSpeed = 2f;
    [Tooltip("Максимальная скорость падения (м/с).")]
    [SerializeField, Min(1f)] private float maxFallSpeed = 50f;
    [Tooltip("Сколько секунд после схода с края ещё можно прыгнуть.")]
    [SerializeField, Min(0f)] private float coyoteTime = 0.1f;
    [Tooltip("Сколько секунд запоминается нажатие прыжка до приземления.")]
    [SerializeField, Min(0f)] private float jumpBufferTime = 0.12f;

    [Header("Camera")]
    [SerializeField] private Transform playerCamera;
    [SerializeField] private float mouseSensitivity = 0.15f;
    [SerializeField] private float maxLookAngle = 85f;

    [Header("Crouching")]
    [SerializeField] private float crouchingHeight = 1.2f;
    [SerializeField] private float crouchingCameraHeight = 0.45f;
    [SerializeField] private float crouchTransitionSpeed = 10f;

    [Header("Head Bob")]
    [SerializeField] private bool enableHeadBob = true;
    [SerializeField, Min(0f)] private float walkBobAmount = 0.03f;
    [SerializeField, Min(0f)] private float sprintBobAmount = 0.045f;
    [SerializeField, Min(0f)] private float crouchBobAmount = 0.01f;
    [Tooltip("Циклов в секунду при скорости ходьбы.")]
    [SerializeField, Min(0f)] private float bobFrequency = 2f;
    [SerializeField, Min(0.1f)] private float bobReturnSpeed = 8f;

    [Header("Landing")]
    [Tooltip("Макс. опускание камеры при приземлении (м). 0 = выключено.")]
    [SerializeField, Min(0f)] private float landingStrength = 0.3f;
    [SerializeField, Min(0.1f)] private float landingRecoverySpeed = 5f;
    [Tooltip("Скорость падения, ниже которой эффекта нет.")]
    [SerializeField, Min(0f)] private float minLandingSpeed = 4f;
    [Tooltip("Скорость падения, при которой эффект максимален.")]
    [SerializeField, Min(0f)] private float maxLandingSpeed = 15f;

    [Header("Safety")]
    [Tooltip("Ограничение dt одного кадра. Защита от гигантского шага после лага/возврата фокуса.")]
    [SerializeField, Min(0.01f)] private float maxFrameTime = 0.05f;
    [Tooltip("Предупреждать в консоли, если WASD зажат >2 с, а персонаж стоит без препятствия.")]
    [SerializeField] private bool debugStallWarning = false;

    // ------------------------------------------------------------------
    //  Константы
    // ------------------------------------------------------------------

    private const float SpeedTolerance = 0.1f;
    private const float GroundedGraceTime = 0.1f;
    private const float LandingDipSmoothTime = 0.04f;
    private const float GroundProbeDistance = 0.3f;
    private const int FocusSettleFrames = 2;
    private const float TwoPi = Mathf.PI * 2f;

    // Общие буферы, чтобы не создавать мусор.
    private static readonly Collider[] OverlapBuffer = new Collider[16];
    private static readonly RaycastHit[] HitBuffer = new RaycastHit[8];

    // ------------------------------------------------------------------
    //  Ввод
    // ------------------------------------------------------------------

    private struct InputFrame
    {
        public Vector2 move;
        public Vector2 look;
        public bool sprint;
        public bool crouch;
        public bool jumpPressed;
        public bool unlockPressed;
        public bool relockPressed;
    }

    private sealed class Controls : IDisposable
    {
        public readonly InputAction Move;
        public readonly InputAction Look;
        public readonly InputAction Sprint;
        public readonly InputAction Crouch;
        public readonly InputAction Jump;
        public readonly InputAction Unlock;
        public readonly InputAction Relock;

        private readonly InputAction[] all;

        public Controls()
        {
            Move = new InputAction("Move", InputActionType.Value);
            Move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w")
                .With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a")
                .With("Right", "<Keyboard>/d");

            Look = new InputAction("Look", InputActionType.Value, "<Mouse>/delta");

            // Удерживаемые клавиши — Value + ReadValue: всегда отражают
            // ТЕКУЩЕЕ состояние контрола, а не запомненное событие.
            Sprint = new InputAction("Sprint", InputActionType.Value, "<Keyboard>/leftShift");

            Crouch = new InputAction("Crouch", InputActionType.Value);
            Crouch.AddBinding("<Keyboard>/leftCtrl");
            Crouch.AddBinding("<Keyboard>/rightCtrl");

            Jump = new InputAction("Jump", InputActionType.Button, "<Keyboard>/space");
            Unlock = new InputAction("Unlock", InputActionType.Button, "<Keyboard>/escape");
            Relock = new InputAction("Relock", InputActionType.Button, "<Mouse>/leftButton");

            all = new[] { Move, Look, Sprint, Crouch, Jump, Unlock, Relock };
        }

        public void Enable()
        {
            foreach (InputAction a in all) a.Enable();
        }

        public void Disable()
        {
            foreach (InputAction a in all) a.Disable();
        }

        /// <summary>Выключить и включить заново: сбрасывает «зависшие» состояния.</summary>
        public void Refresh()
        {
            Disable();
            Enable();
        }

        public void Dispose()
        {
            foreach (InputAction a in all) a.Dispose();
        }
    }

    private Controls controls;
    private bool controlEnabled = true;
    private bool refreshRequested;
    private int lookSkipFrames;
    private int cursorSettleFrames;
    private bool wantsCursorLocked = true;

    // ------------------------------------------------------------------
    //  Состояние
    // ------------------------------------------------------------------

    private CharacterController controller;
    private PlayerSurvival survival;
    private Vector3 horizontalVelocity;   // мировые координаты, y всегда 0
    private float verticalVelocity;
    private bool isGrounded;
    private bool isCrouching;
    private bool isSprinting;
    private float timeSinceGrounded;
    private float jumpBufferTimer;
    private Vector3 groundNormal = Vector3.up;
    private float groundAngle;
    private CollisionFlags lastFlags;

    private float cameraPitch;
    private float standingHeight;
    private float standingCenterY;
    private float standingCameraHeight;

    private Vector3 cameraBaseLocalPosition;
    private float cameraBaseHeight;

    private float bobPhase;
    private float bobAmplitude;

    private float landTarget;
    private float landOffset;
    private float landVelocity;

    private float stallTimer;
    private bool stallReported;

    // ------------------------------------------------------------------
    //  Публичный API (для Inventory/UI и т.п.)
    // ------------------------------------------------------------------

    public bool IsGrounded => isGrounded;
    public bool IsCrouching => isCrouching;
    public bool IsSprinting => isSprinting;

    /// <summary>false — игрок не получает ввод (например, открыт инвентарь). Физика продолжает работать.</summary>
    public bool ControlEnabled
    {
        get => controlEnabled;
        set
        {
            if (controlEnabled == value) return;
            controlEnabled = value;
            ResetInputState();
        }
    }

    public void SetCursorLocked(bool locked)
    {
        wantsCursorLocked = locked;
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;
        if (locked) lookSkipFrames = Mathf.Max(lookSkipFrames, 1);
    }

    /// <summary>Безопасный сброс ввода и накопленных таймеров.</summary>
    public void ResetInputState()
    {
        jumpBufferTimer = 0f;
        stallTimer = 0f;
        lookSkipFrames = Mathf.Max(lookSkipFrames, FocusSettleFrames);

        if (controls != null && isActiveAndEnabled)
            controls.Refresh();
    }

    // ------------------------------------------------------------------
    //  Unity lifecycle
    // ------------------------------------------------------------------

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        survival = GetComponent<PlayerSurvival>();

        if (survival == null)
        {
            Debug.LogError("[PlayerController] PlayerSurvival не найден на Player!", this);
        }
        controls = new Controls();
        standingHeight = controller.height;
        standingCenterY = controller.center.y;

        if (playerCamera != null)
        {
            cameraBaseLocalPosition = playerCamera.localPosition;
            standingCameraHeight = cameraBaseLocalPosition.y;
            cameraBaseHeight = standingCameraHeight;
        }

        controls = new Controls();
    }

    private void OnEnable()
    {
        if (controls == null)
            controls = new Controls();

        controls.Enable();
        InputSystem.onDeviceChange += OnDeviceChange;
    }

    private void OnDisable()
    {
        InputSystem.onDeviceChange -= OnDeviceChange;
        controls.Disable();
    }

    private void OnDestroy()
    {
        controls?.Dispose();
        controls = null;
    }

    private void Start()
    {
        SetCursorLocked(true);
        cursorSettleFrames = 10; // дать Editor/ОС применить блокировку курсора
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        // И при потере, и при возврате фокуса: сбрасываем ввод,
        // чтобы не осталось «зажатых» клавиш и не было скачка мыши.
        ResetInputState();
        horizontalVelocity = hasFocus ? horizontalVelocity : Vector3.zero;

        if (hasFocus)
            cursorSettleFrames = FocusSettleFrames; // курсор вернём через пару кадров
    }

    private void OnDeviceChange(InputDevice device, InputDeviceChange change)
    {
        switch (change)
        {
            case InputDeviceChange.Added:
            case InputDeviceChange.Removed:
            case InputDeviceChange.Disconnected:
            case InputDeviceChange.Reconnected:
                refreshRequested = true; // выполним в Update, не внутри коллбэка
                break;
        }
    }

    private void Update()
    {
        float dt = Mathf.Min(Time.deltaTime, maxFrameTime);
        if (dt <= 0f)
            return;

        if (refreshRequested)
        {
            refreshRequested = false;
            ResetInputState();
        }

        UpdateCursorIntent();

        InputFrame input = ReadInput();

        HandleCursorKeys(input);
        HandleLook(input.look);
        HandleCrouch(input.crouch, dt);
        HandleMovement(input, dt);
        UpdateCameraEffects(dt);
        UpdateStallDiagnostics(input, dt);
    }

    // ------------------------------------------------------------------
    //  Ввод и курсор
    // ------------------------------------------------------------------

    private InputFrame ReadInput()
    {
        InputFrame f = default;

        // Нет фокуса или управление выключено — ввод считается нулевым.
        if (!controlEnabled || !Application.isFocused || controls == null)
            return f;

        f.move = Vector2.ClampMagnitude(controls.Move.ReadValue<Vector2>(), 1f);
        f.look = controls.Look.ReadValue<Vector2>();
        f.sprint = controls.Sprint.ReadValue<float>() > 0.5f;
        f.crouch = controls.Crouch.ReadValue<float>() > 0.5f;
        f.jumpPressed = controls.Jump.WasPressedThisFrame();
        f.unlockPressed = controls.Unlock.WasPressedThisFrame();
        f.relockPressed = controls.Relock.WasPressedThisFrame();
        return f;
    }

    /// <summary>
    /// Следит за тем, хочет ли игрок захваченный курсор, и возвращает его после
    /// возврата фокуса. Не борется с внешним кодом (инвентарь и т.п.): пока окно
    /// в фокусе, мы просто копируем реальное состояние курсора.
    /// </summary>
    private void UpdateCursorIntent()
    {
        if (cursorSettleFrames > 0)
        {
            cursorSettleFrames--;

            if (cursorSettleFrames == 0 && Application.isFocused &&
                wantsCursorLocked && controlEnabled)
            {
                SetCursorLocked(true);
            }
            return;
        }

        if (Application.isFocused)
            wantsCursorLocked = Cursor.lockState == CursorLockMode.Locked;
    }

    private void HandleCursorKeys(InputFrame input)
    {
        if (input.unlockPressed)
        {
            SetCursorLocked(false);
        }
        else if (input.relockPressed && Cursor.lockState == CursorLockMode.None)
        {
            SetCursorLocked(true);
        }
    }

    private void HandleLook(Vector2 look)
    {
        if (lookSkipFrames > 0)
        {
            lookSkipFrames--;
            return;
        }

        if (playerCamera == null || Cursor.lockState != CursorLockMode.Locked)
            return;

        float mouseX = look.x * mouseSensitivity;
        float mouseY = look.y * mouseSensitivity;

        transform.Rotate(0f, mouseX, 0f, Space.Self);

        // На земле поворачиваем накопленную скорость вместе с телом,
        // чтобы поворот камеры не «сносил» персонажа по инерции.
        if (isGrounded)
            horizontalVelocity = Quaternion.Euler(0f, mouseX, 0f) * horizontalVelocity;

        cameraPitch = Mathf.Clamp(cameraPitch - mouseY, -maxLookAngle, maxLookAngle);
        playerCamera.localRotation = Quaternion.Euler(cameraPitch, 0f, 0f);
    }

    // ------------------------------------------------------------------
    //  Присед
    // ------------------------------------------------------------------

    private void HandleCrouch(bool crouchHeld, float dt)
    {
        if (crouchHeld)
            isCrouching = true;
        else if (isCrouching && CanStandUp())
            isCrouching = false;

        float targetHeight = isCrouching ? crouchingHeight : standingHeight;
        float newHeight = Mathf.MoveTowards(controller.height, targetHeight, crouchTransitionSpeed * dt);

        if (!Mathf.Approximately(newHeight, controller.height))
        {
            controller.height = newHeight;
            controller.center = new Vector3(
                controller.center.x,
                standingCenterY - (standingHeight - newHeight) * 0.5f, // ноги остаются на месте
                controller.center.z);
        }

        if (playerCamera != null)
        {
            float targetCameraHeight = isCrouching ? crouchingCameraHeight : standingCameraHeight;
            cameraBaseHeight = Mathf.MoveTowards(cameraBaseHeight, targetCameraHeight, crouchTransitionSpeed * dt);
        }
    }

    /// <summary>Свободно ли место над головой для полного роста.</summary>
    private bool CanStandUp()
    {
        float r = controller.radius;
        float half = standingHeight * 0.5f;
        Vector3 c = controller.center;

        Vector3 bottom = transform.TransformPoint(new Vector3(c.x, standingCenterY - half + r, c.z));
        Vector3 top = transform.TransformPoint(new Vector3(c.x, standingCenterY + half - r, c.z));

        int count = Physics.OverlapCapsuleNonAlloc(
            bottom, top, r * 0.95f, OverlapBuffer, environmentMask, QueryTriggerInteraction.Ignore);

        for (int i = 0; i < count; i++)
        {
            Collider col = OverlapBuffer[i];
            if (col == null || col.transform.IsChildOf(transform))
                continue; // сам игрок и его дочерние коллайдеры не мешают

            return false;
        }

        return true;
    }

    // ------------------------------------------------------------------
    //  Движение
    // ------------------------------------------------------------------

    private void HandleMovement(InputFrame input, float dt)
    {
        // Состояние земли — результат прошлого Move().
        bool wasGrounded = controller.isGrounded;
        UpdateGroundInfo(wasGrounded);
        bool walkable = wasGrounded && groundAngle <= controller.slopeLimit + 1f;

        if (walkable) timeSinceGrounded = 0f;
        else timeSinceGrounded += dt;

        // ---- Горизонталь ----
        Vector3 wish = transform.right * input.move.x + transform.forward * input.move.y;
        wish.y = 0f;
        bool hasInput = wish.sqrMagnitude > 0.0001f;

        bool wantsSprint = input.sprint && hasInput && !isCrouching;

        isSprinting = wantsSprint &&
                      (survival == null || survival.CanSprint);

        if (isSprinting && survival != null)
        {
            survival.DrainStamina(survival.StaminaDrainRate * dt);
        }

        float speed = isCrouching
            ? crouchSpeed
            : (isSprinting ? sprintSpeed : walkSpeed);

        UpdateHorizontalVelocity(wish * speed, hasInput, wasGrounded, dt);

        // ---- Прыжок (с буфером и coyote time) ----
        if (input.jumpPressed) jumpBufferTimer = jumpBufferTime;
        else jumpBufferTimer -= dt;

        bool jumped = false;
        if (jumpBufferTimer > 0f && timeSinceGrounded <= coyoteTime && !isCrouching)
        {
            verticalVelocity = Mathf.Sqrt(jumpHeight * -2f * gravity);
            jumpBufferTimer = 0f;
            timeSinceGrounded = coyoteTime + 1f; // защита от двойного прыжка
            jumped = true;
        }

        // ---- Вертикаль ----
        float verticalDelta;
        if (walkable && !jumped && verticalVelocity <= 0.01f)
        {
            verticalVelocity = -groundStickSpeed;
            verticalDelta = verticalVelocity * dt;
        }
        else
        {
            float old = verticalVelocity;
            verticalVelocity = Mathf.Max(old + gravity * dt, -maxFallSpeed);
            verticalDelta = 0.5f * (old + verticalVelocity) * dt; // не зависит от FPS
        }

        float impactSpeed = -verticalVelocity;

        // ---- Склон: двигаемся вдоль поверхности, сохраняя скорость ----
        Vector3 groundVelocity = horizontalVelocity;
        if (walkable && groundNormal != Vector3.up)
        {
            Vector3 along = Vector3.ProjectOnPlane(horizontalVelocity, groundNormal);
            if (along.sqrMagnitude > 1e-6f)
                groundVelocity = along.normalized * horizontalVelocity.magnitude;
        }

        Vector3 motion = groundVelocity * dt + Vector3.up * verticalDelta;
        lastFlags = controller.Move(motion);

        if ((lastFlags & CollisionFlags.Above) != 0 && verticalVelocity > 0f)
            verticalVelocity = 0f;

        isGrounded = controller.isGrounded;

        if (!wasGrounded && isGrounded)
        {
            OnLanded(impactSpeed);
            verticalVelocity = 0f;
        }
    }

    /// <summary>Плавно приближает горизонтальную скорость к целевой.</summary>
    private void UpdateHorizontalVelocity(Vector3 targetVelocity, bool hasInput, bool grounded, float dt)
    {
        float currentSpeed = horizontalVelocity.magnitude;
        float targetSpeed = targetVelocity.magnitude;

        bool slowingDown = !hasInput || targetSpeed < currentSpeed - SpeedTolerance;
        bool reversing = hasInput && Vector3.Dot(horizontalVelocity, targetVelocity) < 0f;

        float rate = (slowingDown || reversing) ? deceleration : acceleration;
        if (!grounded) rate *= airControl;

        horizontalVelocity = Vector3.MoveTowards(horizontalVelocity, targetVelocity, rate * dt);
    }

    /// <summary>Нормаль и угол поверхности под ногами.</summary>
    private void UpdateGroundInfo(bool grounded)
    {
        groundNormal = Vector3.up;
        groundAngle = 0f;

        if (!grounded)
            return;

        float r = controller.radius;
        Vector3 center = transform.TransformPoint(controller.center);
        Vector3 origin = center + Vector3.down * (controller.height * 0.5f - r) + Vector3.up * 0.05f;

        int count = Physics.SphereCastNonAlloc(
            origin, r * 0.9f, Vector3.down, HitBuffer,
            GroundProbeDistance + 0.05f, environmentMask, QueryTriggerInteraction.Ignore);

        float best = float.MaxValue;
        for (int i = 0; i < count; i++)
        {
            RaycastHit h = HitBuffer[i];
            if (h.collider == null || h.collider.transform.IsChildOf(transform))
                continue;

            if (h.distance < best && h.distance > 0f)
            {
                best = h.distance;
                groundNormal = h.normal;
            }
        }

        groundAngle = Vector3.Angle(groundNormal, Vector3.up);
        if (groundAngle > 89f)
        {
            groundNormal = Vector3.up;
            groundAngle = 0f;
        }
    }

    /// <summary>Вызывается CharacterController'ом при столкновении во время Move().</summary>
    private void OnControllerColliderHit(ControllerColliderHit hit)
    {
        // Гасим скорость, направленную в стену: нет «призрачного» импульса у препятствий.
        float wallThreshold = Mathf.Cos(controller.slopeLimit * Mathf.Deg2Rad);
        if (hit.normal.y >= wallThreshold)
            return; // пол или проходимый склон

        Vector3 n = new Vector3(hit.normal.x, 0f, hit.normal.z);
        if (n.sqrMagnitude < 1e-4f)
            return;

        n.Normalize();
        float into = Vector3.Dot(horizontalVelocity, n);
        if (into < 0f)
            horizontalVelocity -= n * into;
    }

    // ------------------------------------------------------------------
    //  Камера: head bob + приземление
    // ------------------------------------------------------------------

    private void OnLanded(float impactSpeed)
    {
        if (landingStrength <= 0f || impactSpeed <= minLandingSpeed)
            return;

        float t = Mathf.InverseLerp(minLandingSpeed, maxLandingSpeed, impactSpeed);
        landTarget = Mathf.Min(landTarget, -landingStrength * t);
    }

    private void UpdateCameraEffects(float dt)
    {
        if (playerCamera == null)
            return;

        // ---------- Head bob (по реальной скорости: у стены не качается) ----------
        Vector3 v = controller.velocity;
        float groundSpeed = new Vector2(v.x, v.z).magnitude;
        bool grounded = timeSinceGrounded < GroundedGraceTime;
        float targetAmplitude = 0f;

        if (enableHeadBob && grounded)
        {
            float modeAmount;
            float modeSpeed;

            if (isCrouching)
            {
                modeAmount = crouchBobAmount;
                modeSpeed = crouchSpeed;
            }
            else
            {
                float sprintBlend = Mathf.InverseLerp(walkSpeed, sprintSpeed, groundSpeed);
                modeAmount = Mathf.Lerp(walkBobAmount, sprintBobAmount, sprintBlend);
                modeSpeed = walkSpeed;
            }

            targetAmplitude = modeAmount * Mathf.Clamp01(groundSpeed / Mathf.Max(modeSpeed, 0.01f));

            bobPhase = Mathf.Repeat(
                bobPhase + TwoPi * bobFrequency * (groundSpeed / Mathf.Max(walkSpeed, 0.01f)) * dt,
                TwoPi);
        }

        bobAmplitude = Mathf.Lerp(bobAmplitude, targetAmplitude, 1f - Mathf.Exp(-bobReturnSpeed * dt));
        float bobOffset = Mathf.Sin(bobPhase) * bobAmplitude;

        // ---------- Приземление ----------
        landTarget = Mathf.Lerp(landTarget, 0f, 1f - Mathf.Exp(-landingRecoverySpeed * dt));
        if (landTarget > -0.0001f)
            landTarget = 0f;

        landOffset = Mathf.SmoothDamp(landOffset, landTarget, ref landVelocity, LandingDipSmoothTime, Mathf.Infinity, dt);

        if (landTarget == 0f && Mathf.Abs(landOffset) < 0.0001f)
        {
            landOffset = 0f;
            landVelocity = 0f;
        }

        // ---------- Единственная запись localPosition камеры ----------
        Vector3 position = cameraBaseLocalPosition;
        position.y = cameraBaseHeight + bobOffset + landOffset;
        playerCamera.localPosition = position;
    }

    // ------------------------------------------------------------------
    //  Диагностика: поймать «ввод есть, а персонаж стоит»
    // ------------------------------------------------------------------

    private void UpdateStallDiagnostics(InputFrame input, float dt)
    {
        if (!debugStallWarning)
            return;

        Vector3 v = controller.velocity;
        float actual = new Vector2(v.x, v.z).magnitude;
        bool blocked = (lastFlags & CollisionFlags.Sides) != 0;

        if (input.move.sqrMagnitude > 0.01f && actual < 0.1f && !blocked)
        {
            stallTimer += dt;
            if (stallTimer > 2f && !stallReported)
            {
                stallReported = true;
                Debug.LogWarning(
                    $"[PlayerController] Ввод есть, движения нет >2с. " +
                    $"grounded={controller.isGrounded}, crouching={isCrouching}, " +
                    $"focused={Application.isFocused}, cursor={Cursor.lockState}, " +
                    $"timeScale={Time.timeScale}, dt={Time.deltaTime:F3}, flags={lastFlags}, " +
                    $"hVel={horizontalVelocity}", this);
            }
        }
        else
        {
            stallTimer = 0f;
            stallReported = false;
        }
    }
}
