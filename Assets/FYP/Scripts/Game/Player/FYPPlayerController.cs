using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FYP
{
    public enum CombatState
    {
        Idle,
        Windup,
        Active,
        Recovery,
        Dodge,
        Hit
    }

    [Serializable]
    public class AttackSettings
    {
        public string clip;
        public float speed = 1f;
        public Vector2Int[] hitFrames = new Vector2Int[0];
        public int endFrame;
        public bool continuesPrevious;
        public int chargeFrame;
        public bool hyperArmor;
        public float focusCost;
        public float staminaCost;
        public float damage;
        public float poiseDamage;
        public float reach;
        public float hitRadius;
        public int releaseFrame;
        public AnimationCurve rootMotion = new AnimationCurve();

        public AttackSettings()
        {
        }

        public AttackSettings(string clip, float speed, int endFrame, float staminaCost, float damage, float poiseDamage, float reach, float hitRadius, params Vector2Int[] hitFrames)
        {
            this.clip = clip;
            this.speed = speed;
            this.endFrame = endFrame;
            this.staminaCost = staminaCost;
            this.damage = damage;
            this.poiseDamage = poiseDamage;
            this.reach = reach;
            this.hitRadius = hitRadius;
            this.hitFrames = hitFrames;
        }

        public float TimeOf(int frame)
        {
            return frame / 30f / speed;
        }
    }

    public class FYPPlayerController : MonoBehaviour
    {
        [Header("Lock-on")]
        public Transform lockTarget;
        const float maxLockDistance = 60f;

        const float moveSpeed = 2.9f;
        const float sprintSpeed = 4.6f;
        const float sprintStaminaPerSecond = 15f;
        [NonSerialized] public float turnSpeed = 10f;
        const float gravity = -20f;
        public readonly Vector3 arenaCenter;
        float arenaRadius = 28.5f;

        public readonly float maxStamina = 100f;
        const float staminaRegen = 30f;
        const float staminaRegenDelay = 0.6f;

        [NonSerialized] public AttackSettings[] lightCombo =
        {
            new AttackSettings("combo_1", 1.5f, 36, 15, 10, 10, 1.6f, 1.2f, new Vector2Int(24, 27)),
            new AttackSettings("combo_2", 1.5f, 25, 15, 10, 10, 1.6f, 1.3f, new Vector2Int(16, 18)) { continuesPrevious = true },
            new AttackSettings("combo_3", 1.5f, 28, 15, 15, 15, 1.5f, 1.3f, new Vector2Int(17, 20)) { continuesPrevious = true }
        };
        [NonSerialized] public AttackSettings[] heavyCombo =
        {
            new AttackSettings("slash_atk_3", 1.25f, 27, 30, 25, 30, 1.7f, 1.4f, new Vector2Int(19, 21)) { chargeFrame = 15, hyperArmor = true },
            new AttackSettings("slash_atk", 1.3f, 35, 30, 25, 30, 1.6f, 1.5f, new Vector2Int(26, 29)) { chargeFrame = 20, hyperArmor = true }
        };
        readonly AttackSettings rollAttack = new AttackSettings("slash_atk_2", 1.4f, 35, 20, 15, 15, 1.2f, 1.4f, new Vector2Int(21, 24));
        readonly AttackSettings finisher = new AttackSettings("spin_atk", 1.3f, 44, 35, 10, 12, 0, 2.4f, new Vector2Int(11, 14), new Vector2Int(21, 25), new Vector2Int(32, 36)) { hyperArmor = true };
        readonly AttackSettings runningLight = new AttackSettings("slide_atk", 1.3f, 56, 20, 15, 15, 1.7f, 1.3f, new Vector2Int(36, 40));
        readonly AttackSettings jumpAttack = new AttackSettings("jump_atk", 1.25f, 53, 35, 30, 40, 1.8f, 1.5f, new Vector2Int(31, 36)) { hyperArmor = true };
        [NonSerialized] public AttackSettings[] kickCombo =
        {
            new AttackSettings("kick", 1.3f, 34, 15, 5, 35, 1f, 1f, new Vector2Int(16, 19)),
            new AttackSettings("kick_2", 1.3f, 44, 15, 7, 40, 1f, 1f, new Vector2Int(20, 25))
        };
        readonly AttackSettings spell = new AttackSettings("spell_cast", 1.2f, 34, 10, 15, 10, 0, 0) { releaseFrame = 11, focusCost = 15 };
        public readonly AttackSettings groundSlam = new AttackSettings("casting", 1.9f, 99, 20, 50, 80, 0.6f, 4f, new Vector2Int(69, 73)) { hyperArmor = true };
        public readonly float slamCooldown = 10f;
        readonly AttackSettings critical = new AttackSettings("slash_atk_3", 1f, 27, 0, 100, 0, 1.7f, 2.5f, new Vector2Int(19, 21)) { hyperArmor = true };
        const float criticalRange = 4.5f;
        const float comboWindow = 0.6f;
        const float bufferTime = 0.5f;
        const float maxChargeTime = 1f;
        const float chargeBonus = 0.6f;
        const int rollCancelFrames = 3;
        const float hitStop = 0.06f;
        const float heavyHitStop = 0.1f;
        const float attackTurnTime = 0.1f;
        [HideInInspector] public string[] rootMotionClips;
        [HideInInspector] public AnimationCurve[] rootMotionCurves;

        public readonly float maxFocus = 100f;
        const float focusRegen = 4f;

        const float spellSpeed = 20f;
        const float spellRange = 30f;
        const float spellRadius = 0.35f;
        readonly Vector3 spellSpawn = new Vector3(0.2f, 0.27f, 0.9f);

        const float dodgeStaminaCost = 25f;
        const float dodgeDistance = 4f;
        public readonly float dodgeDuration = 0.6f;
        const float dodgeInvulnerableTime = 0.25f;

        public readonly float hitStun = 0.42f;
        public readonly float heavyHitStun = 0.47f;
        public readonly float heavyHitDamage = 30f;

        [NonSerialized] public float stamina;
        [NonSerialized] public bool isLockedOn;
        bool isSprinting;
        [NonSerialized] public bool isBusy;
        [NonSerialized] public CombatState state;
        [NonSerialized] public PlayerAction currentAction;
        Vector3 hitCenter;
        [NonSerialized] public float hitRadius;
        [NonSerialized] public AttackSettings currentAttack;
        [NonSerialized] public bool isCharging;
        [NonSerialized] public float focus;
        float slamReadyAt;
        public PlayerBot bot;
        [NonSerialized] public bool inHitStop;

        public float GetSlamCooldownLeft()
        {
            return Mathf.Max(0, slamReadyAt - Time.time);
        }

        public Health health;
        public Action<PlayerAction> onActionPerformed;
        public Action<PlayerAction, float> onAttackResolved;
        public Action<AttackSettings, int> onHitWindowOpened;
        public Action<float> onStunned;
        public Action<GameObject> onSpellReleased;
        public Action<Vector3, Vector3, float> onHitLanded;
        [NonSerialized] public int attackFrame = -1;

        public enum Command { None, Light, Heavy, Dodge, Kick, Spell, Slam }

        CharacterController controller;
        float verticalSpeed;
        float lastStaminaUseTime;
        bool sprintBlocked;
        Command buffered;
        float bufferedAt;
        string lastChain = "";
        int lastStep;
        float lastActionEnd = -10;
        Coroutine actionRoutine;
        bool canRollCancel;
        string runningChain = "";
        int runningStep;
        float lastFocusUseTime;

        void Awake()
        {
            controller = GetComponent<CharacterController>();
            health = GetComponent<Health>();
            stamina = maxStamina;
            focus = maxFocus;
            health.onDamaged += OnDamaged;
            foreach (AttackSettings[] list in new[] { lightCombo, heavyCombo, kickCombo })
            {
                foreach (AttackSettings attack in list)
                {
                    int i = Array.IndexOf(rootMotionClips, attack.clip);
                    if (i >= 0)
                        attack.rootMotion = rootMotionCurves[i];
                }
            }
        }

        void Update()
        {
            ApplyGravity();
            if (health.IsDead())
                return;

            if (bot != null ? bot.TakeLockOnPress() : Mouse.current.middleButton.wasPressedThisFrame)
                ToggleLockOn();
            if (isLockedOn && !CanLockOn())
                isLockedOn = false;
            if (isLockedOn)
                FaceTarget();

            RegenStamina();
            RegenFocus();

            Command pressed = ReadCommand();
            if (pressed != Command.None)
            {
                buffered = pressed;
                bufferedAt = Time.time;
            }

            Vector2 input = GetMoveInput();
            isSprinting = false;
            bool buffer = buffered != Command.None && Time.time - bufferedAt <= bufferTime;
            if (isBusy && canRollCancel && buffer && buffered == Command.Dodge)
            {
                StopCoroutine(actionRoutine);
                EndAction(runningChain, runningStep);
            }
            if (!isBusy)
            {
                Move(input);
                if (buffer)
                    Perform(buffered, input);
                buffered = Command.None;
            }
        }

        public void ResetForAttempt(Vector3 position, Quaternion rotation)
        {
            StopAllCoroutines();
            isBusy = false;
            isCharging = false;
            inHitStop = false;
            canRollCancel = false;
            state = CombatState.Idle;
            currentAttack = null;
            buffered = Command.None;
            lastChain = "";
            verticalSpeed = 0;
            stamina = maxStamina;
            focus = maxFocus;
            slamReadyAt = 0;
            health.ResetHealth();

            controller.enabled = false;
            transform.position = position;
            transform.rotation = rotation;
            controller.enabled = true;
        }

        Command ReadCommand()
        {
            if (bot != null) return bot.TakeCommand();
            if (Mouse.current.leftButton.wasPressedThisFrame) return Command.Light;
            if (Mouse.current.rightButton.wasPressedThisFrame) return Command.Heavy;
            if (Keyboard.current.spaceKey.wasPressedThisFrame) return Command.Dodge;
            if (Keyboard.current.fKey.wasPressedThisFrame) return Command.Kick;
            if (Keyboard.current.qKey.wasPressedThisFrame) return Command.Spell;
            if (Keyboard.current.eKey.wasPressedThisFrame) return Command.Slam;
            return Command.None;
        }

        void Perform(Command command, Vector2 input)
        {
            bool chaining = Time.time - lastActionEnd <= comboWindow;
            switch (command)
            {
                case Command.Dodge:
                    Dodge(input);
                    break;
                case Command.Light:
                    if (CanCritical())
                        Critical();
                    else if (isSprinting)
                        Attack(runningLight, PlayerAction.SprintAttack, "", 0);
                    else if (chaining && lastChain == "dodge")
                        Attack(rollAttack, PlayerAction.LightAttack, "", 0);
                    else
                    {
                        int step = chaining && lastChain == "light" ? (lastStep + 1) % lightCombo.Length : 0;
                        Attack(lightCombo[step], PlayerAction.LightAttack, "light", step);
                    }
                    break;
                case Command.Heavy:
                    if (isSprinting)
                        Attack(jumpAttack, PlayerAction.JumpAttack, "", 0);
                    else if (chaining && lastChain == "light")
                        Attack(finisher, PlayerAction.HeavyAttack, "", 0);
                    else
                    {
                        int step = chaining && lastChain == "heavy" ? (lastStep + 1) % heavyCombo.Length : 0;
                        Attack(heavyCombo[step], PlayerAction.HeavyAttack, "heavy", step);
                    }
                    break;
                case Command.Kick:
                {
                    int step = chaining && lastChain == "kick" ? (lastStep + 1) % kickCombo.Length : 0;
                    Attack(kickCombo[step], PlayerAction.Kick, "kick", step);
                    break;
                }
                case Command.Spell:
                    Cast(spell, PlayerAction.Spell);
                    break;
                case Command.Slam:
                    if (Time.time >= slamReadyAt)
                    {
                        Attack(groundSlam, PlayerAction.GroundSlam, "", 0);
                        if (currentAttack == groundSlam)
                            slamReadyAt = Time.time + slamCooldown;
                    }
                    break;
            }
        }

        void Cast(AttackSettings cast, PlayerAction action)
        {
            if (focus < cast.focusCost)
                return;
            focus -= cast.focusCost;
            lastFocusUseTime = Time.time;
            Attack(cast, action, "", 0);
        }

        bool CanCritical()
        {
            if (lockTarget == null)
                return false;
            BossController boss = lockTarget.GetComponent<BossController>();
            if (boss == null || boss.state != BossState.Staggered || boss.criticalTaken)
                return false;
            Vector3 fromBoss = transform.position - lockTarget.position;
            fromBoss.y = 0;
            return fromBoss.magnitude <= criticalRange && Vector3.Angle(lockTarget.forward, fromBoss) <= 60;
        }

        void Critical()
        {
            lockTarget.GetComponent<BossController>().criticalTaken = true;
            Vector3 toBoss = lockTarget.position - transform.position;
            toBoss.y = 0;
            transform.rotation = Quaternion.LookRotation(toBoss);
            Attack(critical, PlayerAction.HeavyAttack, "", 0);
        }

        Vector2 GetMoveInput()
        {
            if (bot != null) return bot.move.normalized;
            Vector2 input = Vector2.zero;
            if (Keyboard.current.wKey.isPressed) input.y += 1;
            if (Keyboard.current.sKey.isPressed) input.y -= 1;
            if (Keyboard.current.dKey.isPressed) input.x += 1;
            if (Keyboard.current.aKey.isPressed) input.x -= 1;
            return input.normalized;
        }

        Vector3 GetWorldDirection(Vector2 input)
        {
            Transform reference = isLockedOn ? transform : Camera.main.transform;

            Vector3 forward = reference.forward;
            forward.y = 0;
            forward.Normalize();

            Vector3 right = reference.right;
            right.y = 0;
            right.Normalize();

            return (forward * input.y + right * input.x).normalized;
        }

        void Move(Vector2 input)
        {
            Vector3 direction = GetWorldDirection(input);

            bool shiftHeld = bot != null ? bot.sprint : Keyboard.current.leftShiftKey.isPressed;
            if (!shiftHeld)
                sprintBlocked = false;
            isSprinting = shiftHeld && !sprintBlocked && direction != Vector3.zero && stamina > 0;
            float speed = moveSpeed;
            if (isSprinting)
            {
                speed = sprintSpeed;
                stamina -= sprintStaminaPerSecond * Time.deltaTime;
                if (stamina <= 0)
                {
                    stamina = 0;
                    sprintBlocked = true;
                }
                lastStaminaUseTime = Time.time;
            }

            controller.Move(direction * speed * Time.deltaTime);

            if (!isLockedOn && direction != Vector3.zero)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(direction), turnSpeed * Time.deltaTime);
        }

        void ToggleLockOn()
        {
            if (isLockedOn)
                isLockedOn = false;
            else if (CanLockOn())
                isLockedOn = true;
        }

        bool CanLockOn()
        {
            return lockTarget != null && Vector3.Distance(transform.position, lockTarget.position) <= maxLockDistance;
        }

        void FaceTarget()
        {
            Vector3 toTarget = lockTarget.position - transform.position;
            toTarget.y = 0;
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(toTarget), turnSpeed * Time.deltaTime);
        }

        void LateUpdate()
        {
            Vector3 offset = transform.position - arenaCenter;
            offset.y = 0;
            if (offset.magnitude > arenaRadius)
                controller.Move(offset.normalized * arenaRadius - offset);
        }

        void ApplyGravity()
        {
            if (controller.isGrounded && verticalSpeed < 0)
                verticalSpeed = -2f;
            verticalSpeed += gravity * Time.deltaTime;
            controller.Move(Vector3.up * verticalSpeed * Time.deltaTime);
        }

        void RegenStamina()
        {
            if (isBusy || Time.time - lastStaminaUseTime < staminaRegenDelay)
                return;

            stamina += staminaRegen * Time.deltaTime;
            if (stamina > maxStamina)
                stamina = maxStamina;
        }

        void RegenFocus()
        {
            if (state != CombatState.Idle && currentAttack != null && currentAttack.focusCost > 0)
                return;
            if (Time.time - lastFocusUseTime < 1f)
                return;
            focus = Mathf.Min(maxFocus, focus + focusRegen * Time.deltaTime);
        }

        bool UseStamina(float cost)
        {
            if (stamina <= 0)
                return false;

            stamina -= cost;
            if (stamina < 0)
                stamina = 0;
            lastStaminaUseTime = Time.time;
            return true;
        }

        void Attack(AttackSettings attack, PlayerAction action, string chain, int step)
        {
            if (!UseStamina(attack.staminaCost))
                return;

            currentAttack = attack;
            currentAction = action;
            if (onActionPerformed != null)
                onActionPerformed(action);
            actionRoutine = StartCoroutine(AttackRoutine(attack, action, chain, step));
        }

        void EndAction(string chain, int step)
        {
            lastStaminaUseTime = Time.time;
            attackFrame = -1;
            state = CombatState.Idle;
            isBusy = false;
            isCharging = false;
            inHitStop = false;
            canRollCancel = false;
            currentAttack = null;
            lastChain = chain;
            lastStep = step;
            lastActionEnd = Time.time;
            if (buffered != Command.None)
                bufferedAt = Time.time;
        }

        IEnumerator AttackRoutine(AttackSettings attack, PlayerAction action, string chain, int step)
        {
            isBusy = true;
            canRollCancel = false;
            runningChain = chain;
            runningStep = step;
            state = CombatState.Windup;
            int lastHit = attack.hitFrames.Length > 0 ? attack.hitFrames[attack.hitFrames.Length - 1].y : attack.releaseFrame;
            float charge = 0;
            bool chargeDone = attack.chargeFrame <= 0;

            int firstHit = attack.hitFrames.Length > 0 ? attack.hitFrames[0].x : attack.releaseFrame;
            float aimTime = attackTurnTime;
            Quaternion startRotation = transform.rotation;
            Vector2 held = GetMoveInput();
            Quaternion aimRotation = held != Vector2.zero ? Quaternion.LookRotation(GetWorldDirection(held)) : startRotation;

            List<Health> alreadyHit = new List<Health>();
            int openWindow = -1;
            float damageDealt = 0;
            bool released = false;
            float clipTime = 0;
            float end = attack.TimeOf(attack.endFrame);
            float timer = 0;
            while (timer < end)
            {
                if (!chargeDone && Mathf.FloorToInt(timer * attack.speed * 30) >= attack.chargeFrame)
                {
                    if ((bot != null ? bot.heavyHeld : Mouse.current.rightButton.isPressed) && charge < maxChargeTime)
                    {
                        isCharging = true;
                        charge += Time.deltaTime;
                        yield return null;
                        continue;
                    }
                    chargeDone = true;
                    isCharging = false;
                }

                timer += Time.deltaTime;
                if (!isLockedOn && timer < aimTime + Time.deltaTime)
                    transform.rotation = Quaternion.Slerp(startRotation, aimRotation, Mathf.Clamp01(timer / aimTime));

                float newClipTime = Mathf.Min(timer, end) * attack.speed;
                controller.Move(transform.forward * (attack.rootMotion.Evaluate(newClipTime) - attack.rootMotion.Evaluate(clipTime)));
                clipTime = newClipTime;

                int frame = Mathf.FloorToInt(clipTime * 30);
                attackFrame = frame;
                int window = -1;
                for (int i = 0; i < attack.hitFrames.Length; i++)
                {
                    if (frame >= attack.hitFrames[i].x && frame <= attack.hitFrames[i].y)
                        window = i;
                }
                if (window != openWindow)
                {
                    openWindow = window;
                    alreadyHit.Clear();
                    if (window >= 0 && onHitWindowOpened != null)
                        onHitWindowOpened(attack, window);
                }

                if (window >= 0)
                {
                    state = CombatState.Active;
                    float dealt = HitInSphere(attack, alreadyHit, 1 + chargeBonus * Mathf.Clamp01(charge / maxChargeTime));
                    damageDealt += dealt;
                    if (dealt > 0)
                    {
                        inHitStop = true;
                        yield return new WaitForSeconds(dealt >= 25 ? heavyHitStop : hitStop);
                        inHitStop = false;
                    }
                }
                else
                    state = frame < firstHit ? CombatState.Windup : CombatState.Recovery;
                canRollCancel = frame > lastHit + rollCancelFrames;

                if (attack.releaseFrame > 0 && !released && frame >= attack.releaseFrame)
                {
                    released = true;
                    ShootSpell(attack);
                }
                yield return null;
            }

            if (attack.releaseFrame == 0 && onAttackResolved != null)
                onAttackResolved(action, damageDealt);

            EndAction(chain, step);
        }

        float HitInSphere(AttackSettings attack, List<Health> alreadyHit, float power)
        {
            float dealt = 0;
            hitRadius = attack.hitRadius;
            hitCenter = transform.position + transform.forward * attack.reach;
            Collider[] hits = Physics.OverlapSphere(hitCenter, attack.hitRadius);
            foreach (Collider hit in hits)
            {
                Health target = hit.GetComponentInParent<Health>();
                if (target == null || target == health || alreadyHit.Contains(target))
                    continue;
                alreadyHit.Add(target);
                if (target.TakeDamage(attack.damage * power))
                {
                    dealt += attack.damage * power;
                    if (onHitLanded != null)
                    {
                        Vector3 point = hit.ClosestPoint(hitCenter);
                        onHitLanded(point, (transform.position - point).normalized, attack.damage * power);
                    }
                    BossController boss = target.GetComponent<BossController>();
                    if (boss != null)
                        boss.TakePoiseDamage(attack.poiseDamage * power);
                }
            }
            return dealt;
        }

        void ShootSpell(AttackSettings attack)
        {
            GameObject ball = new GameObject("SpellBall");
            ball.transform.position = transform.TransformPoint(spellSpawn);
            Vector3 direction = transform.forward;
            if (isLockedOn)
                direction = (lockTarget.position + Vector3.up * 2f - ball.transform.position).normalized;
            ball.transform.rotation = Quaternion.LookRotation(direction);

            Projectile projectile = ball.AddComponent<Projectile>();
            projectile.owner = health;
            projectile.speed = spellSpeed;
            projectile.range = spellRange;
            projectile.radius = spellRadius;
            projectile.damage = attack.damage;
            projectile.poiseDamage = attack.poiseDamage;
            projectile.onResolved = OnSpellResolved;
            if (onSpellReleased != null)
                onSpellReleased(ball);
        }

        void OnSpellResolved(float dealt)
        {
            if (onAttackResolved != null)
                onAttackResolved(PlayerAction.Spell, dealt);
        }

        void OnDamaged(float amount)
        {
            if (health.IsDead())
                return;
            if (currentAttack != null && currentAttack.hyperArmor && (state == CombatState.Windup || state == CombatState.Active))
                return;
            StopAllCoroutines();
            actionRoutine = StartCoroutine(HitRoutine(amount >= heavyHitDamage ? heavyHitStun : hitStun));
            if (onStunned != null)
                onStunned(amount);
        }

        IEnumerator HitRoutine(float time)
        {
            isBusy = true;
            isCharging = false;
            inHitStop = false;
            canRollCancel = false;
            state = CombatState.Hit;
            currentAttack = null;
            health.invulnerable = false;
            yield return new WaitForSeconds(time);
            EndAction("", 0);
        }

        void Dodge(Vector2 input)
        {
            if (!UseStamina(dodgeStaminaCost))
                return;

            Vector3 direction = -transform.forward;
            if (input != Vector2.zero)
                direction = GetWorldDirection(input);

            PlayerAction action = GetDodgeAction(direction);
            currentAttack = null;
            currentAction = action;
            if (onActionPerformed != null)
                onActionPerformed(action);
            actionRoutine = StartCoroutine(DodgeRoutine(direction, action));
        }

        PlayerAction GetDodgeAction(Vector3 direction)
        {
            Vector3 toBoss = lockTarget.position - transform.position;
            toBoss.y = 0;
            toBoss.Normalize();

            float forwardAmount = Vector3.Dot(direction, toBoss);
            if (forwardAmount > 0.7f)
                return PlayerAction.DodgeForward;
            if (forwardAmount < -0.7f)
                return PlayerAction.DodgeBack;

            Vector3 rightOfBoss = Vector3.Cross(Vector3.up, toBoss);
            if (Vector3.Dot(direction, rightOfBoss) < 0)
                return PlayerAction.DodgeLeft;
            return PlayerAction.DodgeRight;
        }

        IEnumerator DodgeRoutine(Vector3 direction, PlayerAction action)
        {
            isBusy = true;
            state = CombatState.Dodge;
            health.invulnerable = true;

            float speed = dodgeDistance / dodgeDuration;
            float timer = 0;
            while (timer < dodgeDuration)
            {
                if (timer > dodgeInvulnerableTime)
                    health.invulnerable = false;
                controller.Move(direction * speed * Time.deltaTime);
                timer += Time.deltaTime;
                yield return null;
            }

            health.invulnerable = false;
            EndAction("dodge", 0);
        }
    }

    public class Projectile : MonoBehaviour
    {
        public Health owner;
        [NonSerialized] public float speed = 20f;
        [NonSerialized] public float range = 30f;
        [NonSerialized] public float radius = 0.35f;
        [NonSerialized] public float damage;
        [NonSerialized] public float poiseDamage;
        public System.Action<float> onResolved;

        float travelled;

        void Update()
        {
            float step = speed * Time.deltaTime;
            RaycastHit[] hits = Physics.SphereCastAll(transform.position, radius, transform.forward, step, ~0, QueryTriggerInteraction.Ignore);
            bool found = false;
            RaycastHit hit = new RaycastHit();
            foreach (RaycastHit candidate in hits)
            {
                if (candidate.collider.transform.IsChildOf(transform))
                    continue;
                if (candidate.collider.GetComponentInParent<Health>() == owner)
                    continue;
                if (!found || candidate.distance < hit.distance)
                {
                    hit = candidate;
                    found = true;
                }
            }

            if (found)
            {
                Health target = hit.collider.GetComponentInParent<Health>();
                float dealt = 0;
                if (target != null && target.TakeDamage(damage))
                {
                    dealt = damage;
                    BossController boss = target.GetComponent<BossController>();
                    if (boss != null)
                        boss.TakePoiseDamage(poiseDamage);
                }
                Finish(dealt);
                return;
            }

            transform.position += transform.forward * step;
            travelled += step;
            if (travelled >= range)
                Finish(0);
        }

        void Finish(float dealt)
        {
            if (onResolved != null)
                onResolved(dealt);
            Destroy(gameObject);
        }
    }
}
