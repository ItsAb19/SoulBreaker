using UnityEngine;
using UnityEngine.InputSystem;
using static KatanaMove;

[RequireComponent(typeof(Rigidbody2D), typeof(CapsuleCollider2D))]
[RequireComponent(typeof(SpriteRenderer), typeof(SoulBreakerCombat), typeof(KatanaView))]
public sealed class SoulBreakerPlayer : MonoBehaviour
{
    Rigidbody2D body;
    CapsuleCollider2D capsule;
    SoulBreakerCombat combat;
    KatanaView view;
    Camera stage;
    InputAction move, jump, light;
    ContactFilter2D groundFilter;
    readonly RaycastHit2D[] floor = new RaycastHit2D[1];

    KatanaMove state;
    KatanaClip Clip => KatanaMoves.Get(state);
    float age, clock, coyoteUntil = -1, stop, dodgeStart;
    int direction, facing = 1;
    bool grounded, connected;
    enum Command { None, Light, Heavy, Dodge, Parry, Jump }
    Command queued;
    float expires;

    public string StateName => state.ToString();
    public int FrameIndex => Mathf.Min(Clip.frames - 1, Mathf.FloorToInt(age * Clip.fps + .0001f));
    public bool IsInvulnerable => state == Dodge && Clip.Active(FrameIndex);
    public bool IsParrying => state == Parry && Clip.Active(FrameIndex);
    public bool InHitStop => stop > 0;

    void Awake()
    {
        body = GetComponent<Rigidbody2D>();
        capsule = GetComponent<CapsuleCollider2D>();
        combat = GetComponent<SoulBreakerCombat>();
        view = GetComponent<KatanaView>();
        stage = Camera.main;
        float apex = KatanaMoves.Get(Jump).Duration;
        body.gravityScale = 2 * KatanaMoves.JumpHeight / (apex * apex * -Physics2D.gravity.y);
        groundFilter.SetNormalAngle(45, 135);
        groundFilter.useTriggers = false;
        var actions = InputSystem.actions.FindActionMap("Player", true);
        move = actions.FindAction("Move", true);
        jump = actions.FindAction("Jump", true);
        light = actions.FindAction("Attack", true);
    }

    void ReadControls()
    {
        var k = Keyboard.current;
        var pad = Gamepad.current;
        float axis = move.ReadValue<Vector2>().x;
        if (pad != null && pad.dpad.x.IsActuated()) axis = pad.dpad.x.ReadValue();
        direction = Mathf.Abs(axis) < .2f ? 0 : axis < 0 ? -1 : 1;
        if (k?.tabKey.wasPressedThisFrame == true) view.Swap();

        if (clock > expires) queued = Command.None;
        // Most recent intent wins. Defenses take priority on simultaneous presses.
        if (k?.leftShiftKey.wasPressedThisFrame == true || pad?.buttonEast.wasPressedThisFrame == true)
            queued = Command.Dodge;
        else if (k?.lKey.wasPressedThisFrame == true || pad?.leftShoulder.wasPressedThisFrame == true)
            queued = Command.Parry;
        else if (jump.WasPressedThisFrame()) queued = Command.Jump;
        else if (k?.kKey.wasPressedThisFrame == true || Mouse.current?.rightButton.wasPressedThisFrame == true ||
                 pad?.buttonNorth.wasPressedThisFrame == true) queued = Command.Heavy;
        else if (light.WasPressedThisFrame() || k?.jKey.wasPressedThisFrame == true) queued = Command.Light;
        else return;
        expires = clock + KatanaMoves.Buffer;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        // Hit-stop affects this fighter only. Keep polling inputs while the action clock is stopped.
        if (stop > 0)
        {
            float held = Mathf.Min(stop, dt);
            stop -= held;
            dt -= held;
        }
        clock += dt;
        ReadControls();
        if (InHitStop) return;

        grounded = body.linearVelocityY <= .01f && capsule.Cast(Vector2.down, groundFilter, floor, .035f) > 0;
        if (grounded) coyoteUntil = clock + KatanaMoves.Coyote;
        float previousAge = age;
        float rate = state == Run ? Mathf.Clamp01(Mathf.Abs(body.linearVelocityX) / KatanaMoves.RunSpeed) : 1;
        age += dt * rate;
        if (Clip.loop) age %= Clip.Duration;

        // Sweep over any active frames skipped on a slow display.
        if (Clip.damage > 0 && previousAge * Clip.fps < Clip.recovery && age * Clip.fps >= Clip.active)
        {
            if (combat.Strike(facing,state,previousAge*Clip.fps,age*Clip.fps) && !connected)
            {
                connected = true;
                stop = KatanaMoves.HitStop;
                age = Mathf.Min(age, (Clip.recovery - 1f) / Clip.fps);
            }
        }
        if (!InHitStop) Resolve();
        view.Display(state, age, facing, dt);
    }

    void Resolve()
    {
        if (!grounded && !(queued == Command.Jump && clock <= coyoteUntil))
        {
            Set(body.linearVelocityY > .01f ? Jump : Fall);
            return;
        }

        bool attacking = Clip.damage > 0;
        bool recovery = attacking && FrameIndex >= Clip.recovery;
        bool canAct = state <= Land || age + .00001f >= Clip.Duration;
        if (canAct || recovery)
        {
            if (queued == Command.Dodge) { StartAction(Dodge); return; }
            if (queued == Command.Parry) { StartAction(Parry); return; }
        }
        if (queued == Command.Light && Clip.chain >= 0 && FrameIndex >= Clip.chain)
        {
            StartAction(state == Light1 ? Light2 : Light3);
            return;
        }
        if (!canAct) return;
        if (queued == Command.Jump)
        {
            StartAction(Jump);
            float apex = Clip.Duration;
            body.linearVelocityY = -Physics2D.gravity.y * body.gravityScale * (apex + Time.fixedDeltaTime * .5f);
            coyoteUntil = -1;
            return;
        }
        if (queued == Command.Heavy) { StartAction(Heavy); return; }
        if (queued == Command.Light) { StartAction(Light1); return; }

        if (direction != 0 && Mathf.Abs(BoundedSpeed(direction * KatanaMoves.RunSpeed)) > .001f)
        {
            Set(Run);
            return;
        }
        if (state == Jump || state == Fall) Set(Land);
        else if (state != Land || age >= Clip.Duration) Set(Idle);
    }

    void StartAction(KatanaMove next)
    {
        queued = Command.None;
        if (direction != 0 && next != Light2 && next != Light3) facing = direction;
        if (next == Dodge) dodgeStart = Time.time;
        if (KatanaMoves.Get(next).damage > 0) combat.BeginSwing();
        connected = false;
        Set(next, true);
    }

    void Set(KatanaMove next, bool restart = false)
    {
        if (state == next && !restart) return;
        state = next;
        age = 0;
        view.Begin();
    }

    public void ConfirmParry() => view.Flash();

    void FixedUpdate()
    {
        float speed = 0;
        if (InHitStop) { body.linearVelocityX = 0; return; }
        if (state == Dodge)
        {
            // Integrate a smooth displacement curve independent of the physics tick rate.
            float t = Time.fixedTime - dodgeStart;
            float s0 = Mathf.SmoothStep(0, 1, (t - Time.fixedDeltaTime) / Clip.Duration);
            float s1 = Mathf.SmoothStep(0, 1, t / Clip.Duration);
            speed = facing * KatanaMoves.DodgeDistance * (s1 - s0) / Time.fixedDeltaTime;
        }
        else
        {
            bool mobile = state == Run || state == Jump || state == Fall;
            float target = mobile ? direction * KatanaMoves.RunSpeed : 0;
            float ramp = target == 0 ? KatanaMoves.StepOut : KatanaMoves.StepIn;
            speed = Mathf.MoveTowards(body.linearVelocityX, target, KatanaMoves.RunSpeed * Time.fixedDeltaTime / ramp);
            if (mobile && direction != 0 && speed * direction > 0) facing = direction;
        }
        body.linearVelocityX = BoundedSpeed(speed);
    }

    float BoundedSpeed(float speed)
    {
        if (!stage) return speed;
        float half = Mathf.Min(12, stage.orthographicSize * stage.aspect);
        float edge = Mathf.Max(0, half - 2.25f);
        float x = body.position.x - stage.transform.position.x;
        float dest = Mathf.Clamp(x + speed * Time.fixedDeltaTime, -edge, edge);
        return Mathf.Clamp((dest - x) / Time.fixedDeltaTime, -KatanaMoves.RunSpeed * 2, KatanaMoves.RunSpeed * 2);
    }
}
