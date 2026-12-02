// AI assistance:
//   This script was generated with Claude Code, an AI coding assistant:
//   Anthropic (2026) Claude Code [Large language model].
//   Available at: https://claude.com/claude-code (Accessed: 28 November 2026).

using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace FYP
{
    public class CombatVisuals : MonoBehaviour
    {
        public Material fxMaterial;

        const float slowScale = 0.35f;
        const float slowTime = 1.1f;
        const float knockback = 3.5f;
        const float bossKneelTime = 1.3f;
        const float bossFallTime = 2.4f;
        const float hammerTrailSpeed = 8f;
        const float dustHeight = 2f;

        FYPPlayerController player;
        PlayerAnimation playerAnimation;
        Animator playerModel;
        BossController boss;
        Animator bossModel;

        Transform leftHand;
        Transform rightHand;
        TrailRenderer swordTrail;
        Transform hammerHead;
        TrailRenderer hammerTrail;
        Vector3 lastHeadPosition;
        float attackStartTime;
        BossState lastBossState;

        readonly List<Component> ragdollParts = new List<Component>();
        readonly List<Rigidbody> bodies = new List<Rigidbody>();
        string banner;
        Color bannerColor;
        float bannerShownAt;
        float normalFixedDelta;

        void Start()
        {
            player = FindFirstObjectByType<FYPPlayerController>();
            playerAnimation = player.GetComponentInChildren<PlayerAnimation>();
            playerModel = player.GetComponentInChildren<Animator>();
            boss = FindFirstObjectByType<BossController>();
            bossModel = boss.GetComponentInChildren<Animator>();
            MagicFx.material = fxMaterial;
            normalFixedDelta = Time.fixedDeltaTime;

            leftHand = Find(player.transform, "mixamorig:LeftHand");
            rightHand = Find(player.transform, "mixamorig:RightHand");
            swordTrail = MakeSwordTrail();
            hammerHead = MakeHammerHead();
            if (hammerHead != null)
            {
                hammerTrail = CombatFx.Trail(hammerHead, 2.2f, 0.22f, false);
                lastHeadPosition = hammerHead.position;
            }

            player.onActionPerformed += OnAction;
            player.onSpellReleased += OnSpellReleased;
            player.onHitWindowOpened += OnHitWindowOpened;
            player.onHitLanded += CombatFx.Blood;
            player.health.onDied += OnPlayerDied;
            boss.onAttackStarted += OnBossAttackStarted;
            boss.GetComponent<Health>().onDied += OnBossDied;
            FindFirstObjectByType<AttemptManager>().onAttemptStarted += OnAttemptStarted;
        }

        void Update()
        {
            if (swordTrail != null)
                swordTrail.emitting = SwordSwinging();
            if (hammerHead != null)
                UpdateHammer();
        }

        TrailRenderer MakeSwordTrail()
        {
            Transform sword = null;
            foreach (Transform t in player.GetComponentsInChildren<Transform>())
            {
                if (t.name == "Sword" && t.GetComponent<MeshFilter>() != null)
                    sword = t;
            }
            if (sword == null)
                return null;
            Bounds b = sword.GetComponent<MeshFilter>().sharedMesh.bounds;
            Vector3 along = LongestAxis(b.size);
            Vector3 across = ShortestAxis(b.size);
            Vector3 hand = sword.InverseTransformPoint(sword.parent.position);
            float half = Vector3.Dot(b.size, along) / 2;
            Vector3 endA = b.center + along * half;
            Vector3 endB = b.center - along * half;
            Vector3 tip = endA;
            Vector3 grip = endB;
            if ((endB - hand).sqrMagnitude > (endA - hand).sqrMagnitude)
            {
                tip = endB;
                grip = endA;
            }

            GameObject holder = new GameObject("SwordTrail");
            holder.transform.SetParent(sword, false);
            holder.transform.localPosition = Vector3.Lerp(grip, tip, 0.7f);
            holder.transform.localRotation = Quaternion.LookRotation(across, tip - grip);
            float bladeLength = Vector3.Distance(sword.TransformPoint(grip), sword.TransformPoint(tip));
            return CombatFx.Trail(holder.transform, bladeLength * 0.7f, 0.2f, true);
        }

        Transform MakeHammerHead()
        {
            Transform hammer = null;
            foreach (Transform t in boss.GetComponentsInChildren<Transform>())
            {
                if (t.name == "Knell_Hammer" && t.GetComponent<MeshFilter>() != null)
                    hammer = t;
            }
            if (hammer == null)
                return null;
            Transform hand = Find(boss.transform, "RightHand");
            Bounds b = hammer.GetComponent<MeshFilter>().sharedMesh.bounds;
            Vector3 along = LongestAxis(b.size);
            float half = Vector3.Dot(b.size, along) / 2;
            Vector3 handLocal = b.center;
            if (hand != null)
                handLocal = hammer.InverseTransformPoint(hand.position);
            Vector3 endA = b.center + along * half;
            Vector3 endB = b.center - along * half;
            Vector3 head = endA;
            if ((endB - handLocal).sqrMagnitude > (endA - handLocal).sqrMagnitude)
                head = endB;
            GameObject point = new GameObject("HammerHead");
            point.transform.SetParent(hammer, false);
            point.transform.localPosition = Vector3.Lerp(head, b.center, 0.12f);
            return point.transform;
        }

        static Vector3 LongestAxis(Vector3 size)
        {
            if (size.x >= size.y && size.x >= size.z)
                return Vector3.right;
            if (size.y >= size.z)
                return Vector3.up;
            return Vector3.forward;
        }

        static Vector3 ShortestAxis(Vector3 size)
        {
            if (size.x <= size.y && size.x <= size.z)
                return Vector3.right;
            if (size.y <= size.z)
                return Vector3.up;
            return Vector3.forward;
        }

        bool SwordSwinging()
        {
            AttackSettings attack = player.currentAttack;
            if (attack == null || attack == player.groundSlam || System.Array.IndexOf(player.kickCombo, attack) >= 0)
                return false;
            foreach (Vector2Int w in attack.hitFrames)
            {
                if (player.attackFrame >= w.x - 4 && player.attackFrame <= w.y + 1)
                    return true;
            }
            return false;
        }

        void OnAction(PlayerAction action)
        {
            AttackSettings attack = player.currentAttack;
            if (attack == null)
                return;
            if (action == PlayerAction.Spell && leftHand != null)
                MagicFx.Gather(leftHand, attack.TimeOf(attack.releaseFrame), 0.45f);
            if (action == PlayerAction.GroundSlam)
            {
                float until = attack.TimeOf(attack.hitFrames[0].x);
                if (leftHand != null)
                    MagicFx.Gather(leftHand, until, 0.7f);
                if (rightHand != null)
                    MagicFx.Gather(rightHand, until, 0.7f);
            }
        }

        void OnSpellReleased(GameObject ball)
        {
            MagicFx.Core(ball.transform);
            ParticleSystem trail = MagicFx.Trail(ball.transform);
            ball.GetComponent<Projectile>().onResolved += dealt =>
            {
                trail.transform.SetParent(null, true);
                trail.Stop();
                MagicFx.Burst(ball.transform.position, dealt > 0 ? 120 : 60, 6f, 0.4f);
                if (dealt > 0)
                    CombatFx.Blood(ball.transform.position, -ball.transform.forward, dealt);
            };
        }

        void OnHitWindowOpened(AttackSettings attack, int window)
        {
            if (attack == player.groundSlam)
                MagicFx.GroundBurst(Floor(player.transform.position), attack.hitRadius + attack.reach);
        }

        void OnBossAttackStarted(int index)
        {
            attackStartTime = Time.time;
        }

        void UpdateHammer()
        {
            float speed = (hammerHead.position - lastHeadPosition).magnitude / Mathf.Max(Time.deltaTime, 0.0001f);
            lastHeadPosition = hammerHead.position;

            bool swinging = false;
            if (boss.currentAttack >= 0)
            {
                BossAttack attack = boss.profile.attacks[boss.currentAttack];
                float t = Time.time - attackStartTime;
                swinging = t >= attack.windup - 0.15f && t <= attack.windup + attack.activeTime + 0.05f && speed > hammerTrailSpeed;
            }
            hammerTrail.emitting = swinging;

            if (boss.state == BossState.Active && lastBossState != BossState.Active && boss.currentAttack >= 0)
                OnBossAttackLands(boss.profile.attacks[boss.currentAttack]);
            lastBossState = boss.state;
        }

        void OnBossAttackLands(BossAttack attack)
        {
            if (attack.kind == BossAttackKind.Throw)
                return;
            if (attack.halfAngle >= 180)
            {
                CombatFx.AirRing(Floor(boss.transform.position), attack.innerRadius, attack.outerRadius, 0.3f + attack.outerRadius * 0.012f);
                return;
            }
            Vector3 floor = Floor(hammerHead.position);
            if (hammerHead.position.y - floor.y < dustHeight)
                CombatFx.Dust(floor, attack.kind == BossAttackKind.Leap ? 4f : 3f);
        }

        void OnPlayerDied()
        {
            Vector3 away = player.transform.position - boss.transform.position;
            away.y = 0;
            if (away.sqrMagnitude > 0.01f)
                away = away.normalized;
            else
                away = -player.transform.forward;
            Ragdoll(away * knockback + Vector3.up * knockback * 0.6f);
            CombatFx.Blood(player.transform.position + Vector3.up * 0.4f, away, 60);
            Show("FALLEN", new Color(0.62f, 0.07f, 0.05f));
            SlowDown();
        }

        void OnBossDied()
        {
            Show(boss.profile.name.Split('_')[0].ToUpper() + " SILENCED", new Color(0.86f, 0.7f, 0.35f));
            SlowDown();
            StartCoroutine(BossFall());
        }

        IEnumerator BossFall()
        {
            Transform hips = Find(bossModel.transform, "Hips");
            Transform head = Find(bossModel.transform, "Head");
            yield return new WaitForSeconds(bossKneelTime);
            if (hips != null)
                CombatFx.Dust(Floor(hips.position), 3f);
            yield return new WaitForSeconds(bossFallTime - bossKneelTime);
            Vector3 at = boss.transform.position + boss.transform.forward * 4;
            if (head != null)
                at = head.position;
            CombatFx.Dust(Floor(at), 5f);
            CombatFx.Rubble(Floor(at), 2.5f);
        }

        void OnAttemptStarted(int attempt)
        {
            StopAllCoroutines();
            RestoreTime();
            banner = null;
            Unragdoll();
        }

        void SlowDown()
        {
            if (player.bot == null)
                StartCoroutine(SlowRoutine());
        }

        IEnumerator SlowRoutine()
        {
            float end = Time.unscaledTime + slowTime;
            while (Time.unscaledTime < end)
            {
                float k = 1 - (end - Time.unscaledTime) / slowTime;
                Time.timeScale = Mathf.Lerp(slowScale, 1, k * k);
                Time.fixedDeltaTime = normalFixedDelta * Time.timeScale;
                yield return null;
            }
            RestoreTime();
        }

        void RestoreTime()
        {
            Time.timeScale = 1;
            Time.fixedDeltaTime = normalFixedDelta;
        }

        void Show(string text, Color color)
        {
            banner = text;
            bannerColor = color;
            bannerShownAt = Time.unscaledTime;
        }

        void Ragdoll(Vector3 velocity)
        {
            Unragdoll();
            Transform m = playerModel.transform;
            Transform hips = Find(m, "mixamorig:Hips");
            Transform spine = Find(m, "mixamorig:Spine2");
            Transform neck = Find(m, "mixamorig:Neck");
            Transform head = Find(m, "mixamorig:Head");
            if (hips == null || spine == null || head == null)
                return;

            playerModel.enabled = false;
            playerAnimation.enabled = false;

            Rigidbody hipsBody = Part(hips, null, hips.position, Find(m, "mixamorig:Spine1").position, 0.15f, 12);
            Rigidbody chest = Part(spine, hipsBody, spine.position, neck.position, 0.16f, 10);
            Part(head, chest, head.position, head.position + (head.position - neck.position).normalized * 0.22f, 0.12f, 4);
            foreach (string side in new[] { "Left", "Right" })
            {
                Transform arm = Find(m, "mixamorig:" + side + "Arm");
                Transform fore = Find(m, "mixamorig:" + side + "ForeArm");
                Transform hand = Find(m, "mixamorig:" + side + "Hand");
                Transform upLeg = Find(m, "mixamorig:" + side + "UpLeg");
                Transform leg = Find(m, "mixamorig:" + side + "Leg");
                Transform foot = Find(m, "mixamorig:" + side + "Foot");
                Rigidbody upper = Part(arm, chest, arm.position, fore.position, 0.055f, 2);
                Part(fore, upper, fore.position, hand.position, 0.05f, 1.5f);
                Rigidbody thigh = Part(upLeg, hipsBody, upLeg.position, leg.position, 0.08f, 6);
                Part(leg, thigh, leg.position, foot.position, 0.065f, 4);
            }

            Collider body = player.GetComponent<Collider>();
            foreach (Component c in ragdollParts)
            {
                Collider collider = c as Collider;
                if (collider != null && body != null)
                    Physics.IgnoreCollision(collider, body);
            }
            for (int i = 0; i < bodies.Count; i++)
                bodies[i].linearVelocity = velocity * (0.85f + 0.3f * (i % 3) / 2f);
        }

        Rigidbody Part(Transform bone, Rigidbody parent, Vector3 from, Vector3 to, float radius, float mass)
        {
            CapsuleCollider capsule = bone.gameObject.AddComponent<CapsuleCollider>();
            float scale = bone.lossyScale.x;
            Vector3 local = bone.InverseTransformDirection(to - from);
            int axis = 2;
            if (Mathf.Abs(local.x) > Mathf.Abs(local.y) && Mathf.Abs(local.x) > Mathf.Abs(local.z))
                axis = 0;
            else if (Mathf.Abs(local.y) >= Mathf.Abs(local.x) && Mathf.Abs(local.y) > Mathf.Abs(local.z))
                axis = 1;
            capsule.direction = axis;
            capsule.center = bone.InverseTransformPoint((from + to) / 2);
            capsule.radius = radius / scale;
            capsule.height = (Vector3.Distance(from, to) + radius * 2) / scale;

            Rigidbody rb = bone.gameObject.AddComponent<Rigidbody>();
            rb.mass = mass;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            rb.linearDamping = 0.1f;
            rb.angularDamping = 0.6f;
            ragdollParts.Add(capsule);
            bodies.Add(rb);

            if (parent != null)
            {
                CharacterJoint joint = bone.gameObject.AddComponent<CharacterJoint>();
                joint.connectedBody = parent;
                joint.enableProjection = true;
                SoftJointLimit low = new SoftJointLimit();
                low.limit = -40;
                joint.lowTwistLimit = low;
                SoftJointLimit high = new SoftJointLimit();
                high.limit = 40;
                joint.highTwistLimit = high;
                SoftJointLimit swing = new SoftJointLimit();
                swing.limit = 45;
                joint.swing1Limit = swing;
                joint.swing2Limit = swing;
                ragdollParts.Insert(0, joint);
            }
            ragdollParts.Add(rb);
            return rb;
        }

        void Unragdoll()
        {
            foreach (Component c in ragdollParts)
            {
                if (c != null)
                    DestroyImmediate(c);
            }
            ragdollParts.Clear();
            bodies.Clear();
            playerModel.enabled = true;
            playerAnimation.enabled = true;
        }

        static Transform Find(Transform root, string name)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == name)
                    return t;
            }
            return null;
        }

        static Vector3 Floor(Vector3 at)
        {
            RaycastHit hit;
            if (Physics.Raycast(at + Vector3.up, Vector3.down, out hit, 20f, ~0, QueryTriggerInteraction.Ignore))
                return hit.point;
            return at;
        }

        void OnGUI()
        {
            if (banner == null || Event.current.type != EventType.Repaint)
                return;
            float k = Mathf.Clamp01((Time.unscaledTime - bannerShownAt) / 0.8f);
            RetroGui.Begin();
            float y = RetroGui.Height * 0.42f;
            RetroGui.Fill(0, y - 4, RetroGui.Width, 34, new Color(0, 0, 0, 0.7f * k));
            Color text = bannerColor;
            text.a = k;
            RetroGui.Text(RetroGui.Width / 2, y, banner, text, true, TextAnchor.UpperCenter, 22);
            RetroGui.End();
        }
    }
}
