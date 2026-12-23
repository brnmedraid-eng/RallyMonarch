using System.Collections.Generic;
using UnityEngine;

namespace RallyMonarch
{
    /// <summary>
    /// Deterministic, super-readable 3D arcade ping pong ball with:
    /// - Guaranteed playable bounce arcs + floor/table landing reticle shadow
    /// - Dynamic per-serve BallTypeData behaviors (Standard, Curvy, Heavy, Boomerang, Frost)
    /// - Rising Net collision that rebounds the ball back faster
    /// - Portal Side Rails (Boss #2) & Phantom Decoy Balls
    /// </summary>
    public class BallController : MonoBehaviour
    {
        public const float TableSurfaceY = 1.0f;
        public const float TableHalfWidth = 1.58f;
        public const float TableHalfLength = 2.68f;
        public const float BallRadius = 0.095f;
        public const float PlayerMissZ = -3.45f;
        public const float BossMissZ = 3.55f;

        [Header("References")]
        public RisingNetController risingNet;
        public MagmaHazardController magmaHazards;
        public Transform shadowReticle;
        public TrailRenderer trail;

        [Header("Runtime State")]
        public BallTypeData CurrentBallType { get; private set; }
        public Vector3 Velocity { get; private set; }
        public bool IsInPlay { get; private set; }
        public bool IsHeldForServe { get; private set; }
        public bool HeadingToPlayer => Velocity.z < 0f;
        public int RallyCount { get; private set; }
        public bool LastHitWasPerfect { get; private set; }
        public bool BoomerangArmed { get; private set; }
        public bool BoomerangBonusActive { get; private set; }
        public bool IsMoltenIgnited { get; private set; }
        public bool IsVoidSmash { get; private set; }

        private float baseGravity = 11.6f;
        private float flightTime;
        private float curveSign = 1f;
        private float curvePhaseOffset;
        private bool portalRailsEnabled;
        private bool gravityVortexEnabled;
        private float gravityVortexStrength = 6.2f;
        private float portalCooldown;
        private float netCooldown;
        private float hazardCooldown;
        private bool bouncedOnTargetSide;
        private float rallySpeedBonus;

        private Renderer ballRenderer;
        private MaterialPropertyBlock propBlock;
        private readonly List<DecoyBall> decoyPool = new List<DecoyBall>();

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        private void Awake()
        {
            ballRenderer = GetComponent<Renderer>();
            propBlock = new MaterialPropertyBlock();
            EnsureDecoyPool();
        }

        private void EnsureDecoyPool()
        {
            if (decoyPool.Count > 0) return;
            Shader toonShader = Shader.Find("RallyMonarch/SurrealToon");
            Material decoyMat = new Material(toonShader != null ? toonShader : Shader.Find("Universal Render Pipeline/Unlit"));
            decoyMat.name = "Mat_DecoyBall";
            decoyMat.SetColor("_BaseColor", Palette.PrismCyan);
            decoyMat.SetColor("_OutlineColor", Palette.InkMidnight);
            decoyMat.SetFloat("_OutlineWidth", 0.008f);

            for (int i = 0; i < 4; i++)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                go.name = $"DecoyBall_{i}";
                Destroy(go.GetComponent<Collider>());
                go.transform.localScale = Vector3.one * (BallRadius * 1.9f);
                go.GetComponent<Renderer>().sharedMaterial = decoyMat;
                var decoy = go.AddComponent<DecoyBall>();
                go.SetActive(false);
                decoyPool.Add(decoy);
            }
        }

        public void ConfigureArenaRules(BossData boss)
        {
            portalRailsEnabled = boss != null && boss.portalSideRailsEnabled;
            gravityVortexEnabled = boss != null && boss.gravityVortexEnabled;
            gravityVortexStrength = boss != null ? boss.gravityVortexStrength : 6.2f;
            if (magmaHazards != null) magmaHazards.ConfigureForBoss(boss);
        }

        public void SetBallType(BallTypeData data)
        {
            CurrentBallType = data;
            if (data == null) return;

            transform.localScale = Vector3.one * (BallRadius * 2.0f * data.visualScale);
            ApplyBallVisuals(data.GetColor(), data.emissiveIntensity);
        }

        private void ApplyBallVisuals(Color mainColor, float emissiveIntensity)
        {
            if (ballRenderer != null && propBlock != null)
            {
                ballRenderer.GetPropertyBlock(propBlock);
                propBlock.SetColor(BaseColorId, mainColor);
                propBlock.SetColor(EmissionColorId, Palette.Emissive(mainColor, emissiveIntensity));
                ballRenderer.SetPropertyBlock(propBlock);
            }

            if (trail != null)
            {
                trail.startColor = Palette.WithAlpha(mainColor, 0.85f);
                trail.endColor = Palette.WithAlpha(mainColor, 0.0f);
            }
        }

        public void HoldAt(Vector3 worldPos, float pulseScale = 1f)
        {
            IsInPlay = false;
            IsHeldForServe = true;
            Velocity = Vector3.zero;
            transform.position = worldPos;
            if (CurrentBallType != null)
                transform.localScale = Vector3.one * (BallRadius * 2.0f * CurrentBallType.visualScale * pulseScale);
            if (trail != null) trail.Clear();
            UpdateShadowReticle();
        }

        public void ClearAllDecoys()
        {
            for (int i = 0; i < decoyPool.Count; i++)
            {
                if (decoyPool[i] != null && decoyPool[i].gameObject.activeSelf)
                    decoyPool[i].gameObject.SetActive(false);
            }
        }

        public void LaunchServe(Vector3 startPos, bool towardPlayer, float speed)
        {
            IsHeldForServe = false;
            IsInPlay = true;
            RallyCount = 0;
            rallySpeedBonus = 0f;
            LastHitWasPerfect = false;
            BoomerangBonusActive = false;
            IsMoltenIgnited = false;
            IsVoidSmash = false;
            BoomerangArmed = CurrentBallType != null && CurrentBallType.triggersBoomerang;
            bouncedOnTargetSide = false;
            portalCooldown = 0f;
            netCooldown = 0.25f;
            hazardCooldown = 0.35f;
            flightTime = 0f;
            curveSign = Random.value < 0.5f ? -1f : 1f;
            curvePhaseOffset = Random.Range(0f, Mathf.PI);

            if (CurrentBallType != null)
                transform.localScale = Vector3.one * (BallRadius * 2.0f * CurrentBallType.visualScale);

            float landX = Random.Range(-0.85f, 0.85f);
            float landZ = towardPlayer ? Random.Range(-1.75f, -1.25f) : Random.Range(1.25f, 1.75f);
            float effSpeed = speed * (CurrentBallType != null ? CurrentBallType.speedMultiplier : 1f);
            LaunchBallistic(startPos, new Vector3(landX, TableSurfaceY + BallRadius, landZ), effSpeed, 0.14f);

            if (trail != null) trail.Clear();
            if (risingNet != null) risingNet.SetRallyActive(false);
        }

        public void ReturnShot(Vector3 startPos, bool towardBoss, float targetX, float baseSpeed, bool isPerfect, bool spawnDecoys, bool moltenIgnite = false, bool voidSmash = false)
        {
            IsInPlay = true;
            IsHeldForServe = false;
            RallyCount++;
            LastHitWasPerfect = isPerfect;
            IsMoltenIgnited = moltenIgnite;
            IsVoidSmash = voidSmash;
            bouncedOnTargetSide = false;
            flightTime = 0f;
            netCooldown = 0.08f;
            hazardCooldown = 0.08f;
            curveSign = Random.value < 0.5f ? -1f : 1f;
            curvePhaseOffset = Random.Range(0f, Mathf.PI * 0.5f);

            if (risingNet != null) risingNet.SetRallyActive(true);

            // Rally escalation ramps speed up smoothly with a balanced hard cap
            rallySpeedBonus = Mathf.Min(RallyCount * 0.42f, 4.6f);
            float typeMult = CurrentBallType != null ? CurrentBallType.speedMultiplier : 1f;
            float perfectMult = isPerfect ? 1.24f : 1.0f;
            float voidMult = voidSmash ? 1.22f : 1.0f;
            float maxCap = (voidSmash ? 16.5f : 14.5f) * (CurrentBallType != null ? CurrentBallType.maxSpeedMultiplier : 1f);
            float finalSpeed = Mathf.Clamp((baseSpeed + rallySpeedBonus) * typeMult * perfectMult * voidMult, 6.2f, maxCap);

            float landX = Mathf.Clamp(targetX, -TableHalfWidth + 0.24f, TableHalfWidth - 0.24f);
            float landZ = towardBoss ? Random.Range(1.35f, 2.05f) : Random.Range(-1.95f, -1.25f);

            // Perfect smashes fly slightly flatter & spicier; regular shots arc cleanly above the net
            float arcLift = isPerfect ? 0.02f : 0.14f;
            LaunchBallistic(startPos, new Vector3(landX, TableSurfaceY + BallRadius, landZ), finalSpeed, arcLift);

            // Escalate visual glow with rally heat & paddle effects
            if (CurrentBallType != null)
            {
                Color c = voidSmash
                    ? Palette.VoidGlow
                    : moltenIgnite
                        ? Palette.MagmaGlow
                        : (isPerfect ? Color.Lerp(CurrentBallType.GetColor(), Palette.GiltAccent, 0.45f) : CurrentBallType.GetColor());
                float heat = CurrentBallType.emissiveIntensity + Mathf.Min(RallyCount * 0.14f, 0.9f) + (isPerfect ? 0.65f : 0f) + (moltenIgnite || voidSmash ? 0.75f : 0f);
                ApplyBallVisuals(c, heat);
            }

            // Boomerang ball: when boss blocks/returns it, trigger boomerang snap-back for a double-strike!
            if (!towardBoss && CurrentBallType != null && CurrentBallType.triggersBoomerang && BoomerangArmed)
            {
                BoomerangArmed = false;
                BoomerangBonusActive = true;
                ApplyBallVisuals(Palette.BoomerangAmber, 1.35f);
                if (AudioManager.Instance != null) AudioManager.Instance.PlayAbility();
                if (VfxManager.Instance != null) VfxManager.Instance.EmitBurst(startPos, Palette.BoomerangAmber, 16, 1.3f, 1.1f);
                if (UIManager.Instance != null) UIManager.Instance.ShowCallout("BOOMERANG RETURN!", Palette.BoomerangAmber);
            }
            else if (towardBoss)
            {
                // Re-arm boomerang for boss's block on Boomerang ball
                if (CurrentBallType != null && CurrentBallType.triggersBoomerang)
                    BoomerangArmed = true;
            }

            if (spawnDecoys)
            {
                SpawnDecoyPair(startPos, Velocity);
            }
        }

        private void SpawnDecoyPair(Vector3 startPos, Vector3 realVelocity)
        {
            float[] xOffsets = { -1.65f, 1.65f };
            int spawned = 0;
            for (int i = 0; i < decoyPool.Count && spawned < 2; i++)
            {
                var d = decoyPool[i];
                if (d == null || d.gameObject.activeSelf) continue;
                Vector3 fakeVel = realVelocity;
                fakeVel.x += xOffsets[spawned];
                fakeVel.y += 0.25f;
                d.Launch(startPos, fakeVel, Palette.PrismCyan);
                spawned++;
            }
        }

        private void LaunchBallistic(Vector3 startPos, Vector3 landPos, float speedZ, float extraApex)
        {
            transform.position = startPos;
            float distZ = Mathf.Abs(landPos.z - startPos.z);
            float flightDur = Mathf.Clamp(distZ / Mathf.Max(speedZ, 3.5f), 0.26f, 1.25f);
            float g = baseGravity * (CurrentBallType != null ? CurrentBallType.gravityScale : 1f);

            float vx = (landPos.x - startPos.x) / flightDur;
            float vz = (landPos.z - startPos.z) / flightDur;
            float vy = (landPos.y - startPos.y + 0.5f * g * flightDur * flightDur) / flightDur + extraApex * 4.5f;

            Velocity = new Vector3(vx, vy, vz);
        }

        public float ComputeCurrentDamage(float baseDamage, float paddleDamageBonus)
        {
            float typeMult = CurrentBallType != null ? CurrentBallType.damageMultiplier : 1.0f;
            float rallyBonus = Mathf.Min(RallyCount * 2.2f, 14f);
            float perfectMult = LastHitWasPerfect ? 1.45f : 1.0f;
            float boomerangMult = BoomerangBonusActive ? 1.35f : 1.0f;
            float moltenMult = IsMoltenIgnited ? 1.28f : 1.0f;
            float voidMult = IsVoidSmash ? 1.45f : 1.0f;
            return Mathf.Round((baseDamage + paddleDamageBonus + rallyBonus) * typeMult * perfectMult * boomerangMult * moltenMult * voidMult);
        }

        public Vector3 PredictLandingAtZ(float targetZ)
        {
            if (!IsInPlay || Mathf.Abs(Velocity.z) < 0.05f) return transform.position;
            float dt = (targetZ - transform.position.z) / Velocity.z;
            if (dt < 0f) return transform.position;
            float x = Mathf.Clamp(transform.position.x + Velocity.x * dt, -TableHalfWidth, TableHalfWidth);
            return new Vector3(x, TableSurfaceY + 0.45f, targetZ);
        }

        private void Update()
        {
            if (!IsInPlay)
            {
                UpdateShadowReticle();
                return;
            }
            if (GameManager.Instance != null && GameManager.Instance.State != GameState.Playing)
                return;

            float dt = Time.deltaTime;
            flightTime += dt;
            if (portalCooldown > 0f) portalCooldown -= dt;
            if (netCooldown > 0f) netCooldown -= dt;
            if (hazardCooldown > 0f) hazardCooldown -= dt;

            float g = baseGravity * (CurrentBallType != null ? CurrentBallType.gravityScale : 1f);
            Vector3 vel = Velocity;
            vel.y -= g * dt;

            // Curvy Ball: smooth unpredictable lateral drift
            if (CurrentBallType != null && CurrentBallType.curveStrength > 0.01f)
            {
                float curveAccel = curveSign * CurrentBallType.curveStrength *
                                   Mathf.Sin(flightTime * CurrentBallType.curveFrequency + curvePhaseOffset);
                vel.x += curveAccel * dt;
            }

            // Boss #4 Gravity Vortex: gentle orbital pull near center court bending trajectories into S-curves
            if (gravityVortexEnabled && Mathf.Abs(transform.position.z) < 1.85f)
            {
                float vortexWave = Mathf.Sin(Time.time * 2.8f + transform.position.z * 1.4f);
                vel.x += vortexWave * gravityVortexStrength * dt;
            }

            Vector3 prevPos = transform.position;
            Vector3 nextPos = prevPos + vel * dt;

            // Boss #3 Magma Pillar Hazard collision (shatter on Molten/Void strikes, else ricochet!)
            if (magmaHazards != null && hazardCooldown <= 0f)
            {
                int hazResult = magmaHazards.CheckBallCollision(nextPos, IsMoltenIgnited || IsVoidSmash, out Vector3 hitPillar);
                if (hazResult == 2)
                {
                    hazardCooldown = 0.25f;
                    vel.z *= 1.12f;
                    if (UIManager.Instance != null) UIManager.Instance.ShowCallout("MAGMA SHATTERED!", Palette.MagmaGlow);
                }
                else if (hazResult == 1)
                {
                    hazardCooldown = 0.28f;
                    float deflectSign = (nextPos.x >= hitPillar.x) ? 1f : -1f;
                    vel.x = deflectSign * Mathf.Clamp(Mathf.Abs(vel.x) + 3.4f, 3.2f, 6.2f);
                    vel.y = Mathf.Max(vel.y, 2.4f);
                    if (UIManager.Instance != null) UIManager.Instance.ShowCallout("MAGMA RICOCHET!", Palette.MagmaGlow);
                }
            }

            // Portal Side Rails (Boss #2): wrap left <-> right smoothly
            if (portalRailsEnabled && portalCooldown <= 0f && Mathf.Abs(nextPos.x) > TableHalfWidth)
            {
                Vector3 entryPos = nextPos;
                float sign = Mathf.Sign(nextPos.x);
                nextPos.x = -sign * (TableHalfWidth - 0.08f);
                portalCooldown = 0.22f;

                if (trail != null) trail.Clear();
                if (VfxManager.Instance != null)
                {
                    VfxManager.Instance.EmitBurst(entryPos, Palette.PrismCyan, 12, 1.0f, 0.9f);
                    VfxManager.Instance.EmitBurst(nextPos, Palette.PrismCyan, 12, 1.0f, 0.9f);
                }
                if (AudioManager.Instance != null) AudioManager.Instance.PlayBallShift();
            }
            else if (!portalRailsEnabled && Mathf.Abs(nextPos.x) > TableHalfWidth + 0.35f)
            {
                // Soft architectural boundary cushion so curved balls never escape off-screen unfairly
                nextPos.x = Mathf.Sign(nextPos.x) * (TableHalfWidth + 0.35f);
                vel.x = -vel.x * 0.65f;
            }

            // Rising Net collision check when crossing Z = 0
            if (risingNet != null && netCooldown <= 0f && (prevPos.z * nextPos.z <= 0f))
            {
                float tCross = Mathf.Abs(prevPos.z - nextPos.z) > 0.0001f
                    ? Mathf.Abs(prevPos.z) / Mathf.Abs(prevPos.z - nextPos.z)
                    : 0.5f;
                float crossY = Mathf.Lerp(prevPos.y, nextPos.y, tCross);
                float crossX = Mathf.Lerp(prevPos.x, nextPos.x, tCross);

                if (crossY - BallRadius < risingNet.CurrentTopY && Mathf.Abs(crossX) <= TableHalfWidth + 0.15f)
                {
                    netCooldown = 0.35f;
                    bool wasHeadingToBoss = vel.z > 0f;
                    Vector3 hitPos = new Vector3(crossX, crossY, wasHeadingToBoss ? -0.06f : 0.06f);
                    risingNet.TriggerReboundFlash(hitPos);

                    // Rebound straight back to the hitter FASTER (user's exact Rising Net twist!)
                    float reboundSpeed = Mathf.Clamp(Mathf.Abs(vel.z) * risingNet.reboundSpeedMultiplier, 8.5f, 15.2f);
                    float backLandX = Mathf.Clamp(crossX + Random.Range(-0.45f, 0.45f), -TableHalfWidth + 0.25f, TableHalfWidth - 0.25f);
                    float backLandZ = wasHeadingToBoss ? Random.Range(-1.75f, -1.25f) : Random.Range(1.25f, 1.75f);
                    LaunchBallistic(hitPos, new Vector3(backLandX, TableSurfaceY + BallRadius, backLandZ), reboundSpeed, 0.12f);

                    if (UIManager.Instance != null)
                        UIManager.Instance.ShowCallout("NET REBOUND!", Palette.GiltAccent);
                    UpdateShadowReticle();
                    return;
                }
            }

            // Table surface bounce
            if (nextPos.y <= TableSurfaceY + BallRadius &&
                vel.y < 0f &&
                Mathf.Abs(nextPos.x) <= TableHalfWidth + 0.12f &&
                Mathf.Abs(nextPos.z) <= TableHalfLength + 0.12f)
            {
                nextPos.y = TableSurfaceY + BallRadius;
                float minBounceVy = CurrentBallType != null && CurrentBallType.kind == BallKind.Heavy ? 3.85f : 4.25f;
                vel.y = Mathf.Clamp(Mathf.Abs(vel.y) * 0.76f, minBounceVy, 5.75f);
                bouncedOnTargetSide = true;

                bool isHeavy = CurrentBallType != null && CurrentBallType.kind == BallKind.Heavy;
                if (AudioManager.Instance != null) AudioManager.Instance.PlayTableBounce(isHeavy);
                if (VfxManager.Instance != null)
                {
                    Color ringCol = CurrentBallType != null ? CurrentBallType.GetColor() : Palette.ParchmentIvory;
                    VfxManager.Instance.EmitBurst(new Vector3(nextPos.x, TableSurfaceY + 0.02f, nextPos.z), ringCol, isHeavy ? 12 : 6, 0.7f, 0.75f);
                }
            }

            Velocity = vel;
            transform.position = nextPos;
            transform.Rotate(new Vector3(vel.z, 0f, -vel.x) * (dt * 65f), Space.World);
            UpdateShadowReticle();

            // Check point scored / damage dealt
            if (nextPos.z < PlayerMissZ || (bouncedOnTargetSide && nextPos.y < 0.35f && nextPos.z < 0f))
            {
                IsInPlay = false;
                if (risingNet != null) risingNet.SetRallyActive(false);
                if (GameManager.Instance != null) GameManager.Instance.OnPointScored(playerScored: false, impactPos: nextPos);
            }
            else if (nextPos.z > BossMissZ || (bouncedOnTargetSide && nextPos.y < 0.35f && nextPos.z > 0f))
            {
                IsInPlay = false;
                if (risingNet != null) risingNet.SetRallyActive(false);
                if (GameManager.Instance != null) GameManager.Instance.OnPointScored(playerScored: true, impactPos: nextPos);
            }
        }

        private void UpdateShadowReticle()
        {
            if (shadowReticle == null) return;
            Vector3 p = transform.position;
            bool overTable = Mathf.Abs(p.x) <= TableHalfWidth + 0.25f && Mathf.Abs(p.z) <= TableHalfLength + 0.25f;
            shadowReticle.gameObject.SetActive(overTable && (IsInPlay || IsHeldForServe));
            if (!shadowReticle.gameObject.activeSelf) return;

            shadowReticle.position = new Vector3(
                Mathf.Clamp(p.x, -TableHalfWidth, TableHalfWidth),
                TableSurfaceY + 0.012f,
                Mathf.Clamp(p.z, -TableHalfLength, TableHalfLength)
            );
            float height = Mathf.Max(0f, p.y - TableSurfaceY);
            float s = Mathf.Lerp(0.28f, 0.09f, Mathf.Clamp01(height / 1.8f));
            shadowReticle.localScale = new Vector3(s, 0.008f, s);
        }
    }
}
