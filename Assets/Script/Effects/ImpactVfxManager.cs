using System.Collections;
using System.Collections.Generic;
using Soccer3D.Data;
using Soccer3D.Gameplay;
using Soccer3D.Visuals;
using UnityEngine;

namespace Soccer3D.Effects
{
    public class ImpactVfxManager : MonoBehaviour
    {
        public static ImpactVfxManager Instance { get; private set; }

        public enum ReplayVfxKind
        {
            HissatsuSkill,
            BallFlightAura,
            BallStealImpact,
            OpponentHitReaction,
            ShotImpact,
            FireTornadoVortex,
            FireTornadoImpact,
            DashBurst,
            CloneMirage,
            GodHand,
            MajinTheHand
        }

        public struct RecordedVfxEvent
        {
            public float time;
            public ReplayVfxKind kind;
            public PlayerHissatsuType skill;
            public Transform actorTransform;
            public SoccerBall ball;
            public Vector3 posA;
            public Vector3 posB;
            public Vector3 dir;
            public Color color;
            public float duration;
            public ImpactVfxType vfxType;
            public HissatsuHitReactionType reaction;
            public bool flag;
        }

        private const int MaxRecordedVfxEvents = 64;
        private readonly List<RecordedVfxEvent> _recordedVfxEvents = new List<RecordedVfxEvent>(MaxRecordedVfxEvents);
        public bool IsReplayingVfx { get; private set; }

        public void BeginReplayVfxPlayback()
        {
            IsReplayingVfx = true;
        }

        public void EndReplayVfxPlayback()
        {
            IsReplayingVfx = false;
            StopBallAura();
        }

        public void ClearRecordedVfxEvents()
        {
            _recordedVfxEvents.Clear();
        }

        private void RecordVfxEvent(RecordedVfxEvent ev)
        {
            if (IsReplayingVfx) return;
            ev.time = Time.time;
            if (_recordedVfxEvents.Count >= MaxRecordedVfxEvents)
                _recordedVfxEvents.RemoveAt(0);
            _recordedVfxEvents.Add(ev);
        }

        public List<RecordedVfxEvent> GetRecordedEventsInWindow(float startTime, float endTime)
        {
            List<RecordedVfxEvent> list = new List<RecordedVfxEvent>();
            for (int i = 0; i < _recordedVfxEvents.Count; i++)
            {
                RecordedVfxEvent ev = _recordedVfxEvents[i];
                if (ev.time >= startTime && ev.time <= endTime)
                    list.Add(ev);
            }
            return list;
        }

        public void ReplayRecordedVfxEvent(RecordedVfxEvent ev, float remainingReplaySec)
        {
            bool prev = IsReplayingVfx;
            IsReplayingVfx = true;
            float clampedDur = Mathf.Clamp(ev.duration * 1.45f, 0.72f, Mathf.Max(0.80f, remainingReplaySec + 0.14f));
            try
            {
                switch (ev.kind)
                {
                    case ReplayVfxKind.HissatsuSkill:
                        if (ev.actorTransform != null)
                            SpawnHissatsuSkillVfx(ev.skill, ev.actorTransform, ev.ball, ev.dir, ev.color, clampedDur, overrideOrigin: ev.posA);
                        break;

                    case ReplayVfxKind.BallFlightAura:
                        if (ev.ball != null)
                            SpawnHissatsuBallFlightAura(ev.ball, ev.dir, ev.color, clampedDur);
                        break;

                    case ReplayVfxKind.BallStealImpact:
                        SpawnBallStealImpactVfx(ev.posA, ev.posB, ev.color);
                        break;

                    case ReplayVfxKind.OpponentHitReaction:
                        if (ev.actorTransform != null)
                            SpawnOpponentHitReactionVfx(ev.actorTransform, ev.reaction, ev.color, clampedDur);
                        break;

                    case ReplayVfxKind.ShotImpact:
                        TriggerShotImpactVfx(ev.posA, ev.ball, ev.dir, ev.vfxType, ev.flag);
                        break;

                    case ReplayVfxKind.FireTornadoVortex:
                        if (ev.actorTransform != null)
                            SpawnFireTornadoVortex(ev.actorTransform, clampedDur);
                        break;

                    case ReplayVfxKind.FireTornadoImpact:
                        TriggerFireTornadoImpactVfx(ev.posA, ev.ball, ev.dir);
                        break;

                    case ReplayVfxKind.DashBurst:
                        TriggerDashBurstVfx(ev.posA, ev.dir, ev.flag);
                        break;

                    case ReplayVfxKind.CloneMirage:
                        TriggerCloneMirageBurstVfx(ev.posA, ev.flag);
                        break;

                    case ReplayVfxKind.GodHand:
                        SpawnGodHand3D(ev.posA, ev.dir, clampedDur);
                        break;

                    case ReplayVfxKind.MajinTheHand:
                        SpawnMajinTheHand3D(ev.posA, ev.dir, clampedDur);
                        break;
                }
            }
            finally
            {
                IsReplayingVfx = prev;
            }
        }

        private SoccerBall _trackedBall;
        private GameObject _ballAuraRoot;
        private TrailRenderer _mainTrail;
        private TrailRenderer _spiralTrail;
        private Transform _spiralPivot;
        private ParticleSystem _flightParticles;
        private Light _ballLight;
        private Renderer _coreRenderer;
        private float _auraTimer;

        private void Awake()
        {
            Instance = this;
        }

        public static void GetVfxPalette(ImpactVfxType type, out Color coreColor, out Color trailColor, out Color accentColor)
        {
            switch (type)
            {
                case ImpactVfxType.BlazingFire:
                    coreColor = new Color(1.0f, 0.52f, 0.08f, 0.9f);
                    trailColor = new Color(1.0f, 0.26f, 0.04f, 0.95f);
                    accentColor = new Color(1.0f, 0.90f, 0.25f, 1.0f);
                    break;

                case ImpactVfxType.NeonLaser:
                    coreColor = new Color(0.10f, 0.92f, 1.0f, 0.9f);
                    trailColor = new Color(0.05f, 0.65f, 1.0f, 0.95f);
                    accentColor = new Color(1.0f, 0.18f, 0.85f, 1.0f);
                    break;

                case ImpactVfxType.CosmicPlasma:
                    coreColor = new Color(0.68f, 0.20f, 1.0f, 0.9f);
                    trailColor = new Color(0.95f, 0.15f, 0.72f, 0.95f);
                    accentColor = new Color(0.38f, 0.85f, 1.0f, 1.0f);
                    break;

                case ImpactVfxType.GoldenLightning:
                    coreColor = new Color(1.0f, 0.88f, 0.18f, 0.9f);
                    trailColor = new Color(1.0f, 0.65f, 0.08f, 0.95f);
                    accentColor = new Color(0.75f, 0.95f, 1.0f, 1.0f);
                    break;

                default: // EmeraldSonic
                    coreColor = new Color(0.12f, 1.0f, 0.55f, 0.9f);
                    trailColor = new Color(0.05f, 0.88f, 0.75f, 0.95f);
                    accentColor = new Color(0.82f, 1.0f, 0.35f, 1.0f);
                    break;
            }
        }

        private void Update()
        {
            if (_ballAuraRoot == null || !_ballAuraRoot.activeSelf || _trackedBall == null)
                return;

            _ballAuraRoot.transform.position = _trackedBall.transform.position;
            if (_spiralPivot != null)
            {
                _spiralPivot.Rotate(0f, 0f, 1080f * Time.deltaTime, Space.Self);
                if (_trackedBall.Rb != null && _trackedBall.Rb.linearVelocity.sqrMagnitude > 0.5f)
                    _ballAuraRoot.transform.rotation = Quaternion.LookRotation(_trackedBall.Rb.linearVelocity.normalized);
            }

            _auraTimer -= Time.deltaTime;
            bool shouldStop = _auraTimer <= 0f || !_trackedBall.IsSuperShotActive || _trackedBall.CurrentOwner != null;
            if (shouldStop)
            {
                StopBallAura();
            }
        }

        public void TriggerShotImpactVfx(Vector3 footPos, SoccerBall ball, Vector3 shotDir, ImpactVfxType vfxType, bool isAcrobatic)
        {
            RecordVfxEvent(new RecordedVfxEvent
            {
                kind = ReplayVfxKind.ShotImpact,
                posA = footPos,
                ball = ball,
                dir = shotDir,
                vfxType = vfxType,
                flag = isAcrobatic,
                duration = 1.2f
            });

            GetVfxPalette(vfxType, out Color coreCol, out Color trailCol, out Color accentCol);

            float scaleMult = isAcrobatic ? 1.45f : 1.0f;

            // 1. 발 타격 지점 쇼크웨이브 링 & 스파크 폭발
            StartCoroutine(SpawnShockwaveRing(footPos, shotDir, coreCol, accentCol, scaleMult));
            SpawnImpactBurstParticles(footPos, shotDir, coreCol, accentCol, isAcrobatic ? 75 : 45);

            // 2. 레이저 / 번개 계열(또는 아크로바틱 슛)은 전광석화 라이트닝/레이저 줄기 추가!
            if (vfxType == ImpactVfxType.NeonLaser || vfxType == ImpactVfxType.GoldenLightning || isAcrobatic)
            {
                StartCoroutine(SpawnLaserArcBolts(footPos, shotDir, accentCol, coreCol, vfxType == ImpactVfxType.NeonLaser));
            }

            // 3. 날아가는 공에 불꽃/레이저 오라 + 트레일 부착!
            if (ball != null)
            {
                AttachFlightAura(ball, vfxType, coreCol, trailCol, accentCol, isAcrobatic);
            }
        }

        /// <summary>
        /// 스페이스 2연타 순간 돌진 탈취(Blitz Dash) 및 어깨 밀치기 발동 시 소닉 쇼크웨이브 연출
        /// </summary>
        public void TriggerDashBurstVfx(Vector3 worldPos, Vector3 dashDir, bool isHeavyBlitz = true)
        {
            RecordVfxEvent(new RecordedVfxEvent
            {
                kind = ReplayVfxKind.DashBurst,
                posA = worldPos,
                dir = dashDir,
                flag = isHeavyBlitz,
                duration = 0.8f
            });

            Vector3 dir = dashDir.sqrMagnitude > 0.001f ? dashDir.normalized : Vector3.forward;
            Color coreCol = isHeavyBlitz
                ? new Color(0.15f, 0.96f, 1.0f, 0.95f)
                : new Color(0.30f, 1.0f, 0.65f, 0.90f);
            Color accentCol = isHeavyBlitz
                ? new Color(0.85f, 1.0f, 0.40f, 1.0f)
                : new Color(1.0f, 0.92f, 0.35f, 1.0f);

            StartCoroutine(SpawnShockwaveRing(worldPos, dir, coreCol, accentCol, isHeavyBlitz ? 1.20f : 0.85f));
            SpawnImpactBurstParticles(worldPos, -dir, coreCol, accentCol, isHeavyBlitz ? 42 : 24);
        }

        /// <summary>
        /// 분신 슛(↓↓ D D) 분신 전개 및 가짜 분신 소멸 시 잔상 폭발 이펙트
        /// </summary>
        public void TriggerCloneMirageBurstVfx(Vector3 worldPos, bool isVanish = false)
        {
            RecordVfxEvent(new RecordedVfxEvent
            {
                kind = ReplayVfxKind.CloneMirage,
                posA = worldPos,
                flag = isVanish,
                duration = 0.9f
            });

            Color coreCol = isVanish
                ? new Color(0.74f, 0.30f, 1.0f, 0.92f)
                : new Color(0.22f, 0.88f, 1.0f, 0.95f);
            Color accentCol = isVanish
                ? new Color(0.32f, 0.95f, 1.0f, 1.0f)
                : new Color(0.90f, 0.45f, 1.0f, 1.0f);

            StartCoroutine(SpawnShockwaveRing(worldPos + Vector3.up * 0.95f, Vector3.up, coreCol, accentCol, isVanish ? 0.95f : 1.35f));
            SpawnImpactBurstParticles(worldPos + Vector3.up * 0.95f, Vector3.up, coreCol, accentCol, isVanish ? 36 : 55);
        }

        /// <summary>
        /// 썬더일레븐 '파이어 토네이도(Z+D × 2)' 전용 3D 화염 회오리 기둥(Spiral Fire Vortex) 생성!
        /// 바닥에서 공중까지 나선형 불꽃 리본 3줄 + 상승 화염 링 + 소용돌이 불티 파티클 + 다이나믹 화염 조명!
        /// </summary>
        public GameObject SpawnFireTornadoVortex(Transform anchorTransform, float durationRealtime = 0.96f)
        {
            if (anchorTransform != null)
            {
                RecordVfxEvent(new RecordedVfxEvent
                {
                    kind = ReplayVfxKind.FireTornadoVortex,
                    actorTransform = anchorTransform,
                    posA = anchorTransform.position,
                    duration = durationRealtime
                });
            }

            GameObject root = new GameObject("FireTornadoVortex3D");
            if (anchorTransform != null)
                root.transform.position = anchorTransform.position;

            StartCoroutine(AnimateFireTornadoVortex(root, anchorTransform, durationRealtime));
            return root;
        }

        /// <summary>
        /// 파이어 토네이도 타격 순간 초강력 3중 슈퍼노바 화염 폭발 + 수직 화염 기둥 + 대형 불꽃 유성 오라 발사!
        /// </summary>
        public void TriggerFireTornadoImpactVfx(Vector3 footPos, SoccerBall ball, Vector3 shotDir)
        {
            RecordVfxEvent(new RecordedVfxEvent
            {
                kind = ReplayVfxKind.FireTornadoImpact,
                posA = footPos,
                ball = ball,
                dir = shotDir,
                duration = 1.45f
            });

            Color fireWhite = new Color(1.0f, 0.98f, 0.72f, 1.0f);
            Color fireCore = new Color(1.0f, 0.48f, 0.05f, 0.98f);
            Color fireTrail = new Color(1.0f, 0.16f, 0.02f, 0.98f);
            Color fireGold = new Color(1.0f, 0.90f, 0.22f, 1.0f);

            // 1. 3중 대형 슈퍼노바 화염 쇼크웨이브 링 & 초대형 다중 불꽃 스파크 폭발
            StartCoroutine(SpawnShockwaveRing(footPos, shotDir, fireWhite, fireGold, 2.45f));
            StartCoroutine(SpawnShockwaveRing(footPos + shotDir * 0.30f, shotDir, fireCore, fireGold, 1.95f));
            StartCoroutine(SpawnShockwaveRing(footPos + shotDir * 0.65f, shotDir, fireTrail, fireCore, 1.45f));
            StartCoroutine(SpawnShockwaveRing(new Vector3(footPos.x, 0.12f, footPos.z), Vector3.up, fireCore, fireGold, 2.60f));
            StartCoroutine(SpawnFireTornadoImpactPillar(new Vector3(footPos.x, 0.05f, footPos.z), fireGold, fireTrail));

            SpawnImpactBurstParticles(footPos, shotDir, fireCore, fireGold, 180);
            SpawnImpactBurstParticles(footPos, Vector3.up, fireTrail, fireGold, 95);
            SpawnImpactBurstParticles(footPos, -shotDir, fireWhite, fireCore, 65);

            // 2. 사방 + 정면으로 작렬하는 2중 화염 플라즈마 섬광 아크
            StartCoroutine(SpawnLaserArcBolts(footPos, shotDir, fireGold, fireTrail, straightLaserBeam: false));
            StartCoroutine(SpawnLaserArcBolts(footPos, shotDir, fireWhite, fireCore, straightLaserBeam: true));

            // 3. 날아가는 공에 초강화 BlazingFire 유성 오라 부착!
            if (ball != null)
            {
                AttachFlightAura(ball, ImpactVfxType.BlazingFire, fireCore, fireTrail, fireGold, isAcrobatic: true);
                if (_mainTrail != null)
                {
                    _mainTrail.time = 0.68f;
                    _mainTrail.startWidth = 1.15f;
                }
                if (_spiralTrail != null)
                {
                    _spiralTrail.time = 0.46f;
                    _spiralTrail.startWidth = 0.38f;
                }
                if (_ballLight != null)
                {
                    _ballLight.intensity = 14.0f;
                    _ballLight.range = 15.0f;
                }
                _auraTimer = 3.4f;
            }
        }

        private IEnumerator SpawnFireTornadoImpactPillar(Vector3 groundPos, Color innerCol, Color outerCol)
        {
            GameObject pillar = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pillar.name = "FireTornadoImpactPillar";
            Destroy(pillar.GetComponent<Collider>());
            pillar.transform.position = groundPos + Vector3.up * 2.8f;
            Material mat = MaterialHelper.CreateAdditiveVfxMaterial(innerCol, 5.2f);
            Renderer rend = pillar.GetComponent<Renderer>();
            rend.sharedMaterial = mat;
            rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            float dur = 0.42f;
            float elapsed = 0f;
            while (elapsed < dur && pillar != null)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / dur);
                float easeOut = 1f - (1f - t) * (1f - t);
                float radius = Mathf.Lerp(0.45f, 2.35f, easeOut) * (1f - t * 0.35f);
                float halfH = Mathf.Lerp(1.6f, 4.2f, easeOut);
                pillar.transform.localScale = new Vector3(radius, halfH, radius);
                pillar.transform.position = groundPos + Vector3.up * halfH;
                pillar.transform.Rotate(0f, Time.unscaledDeltaTime * 540f, 0f, Space.Self);

                float alpha = (1f - t) * (1f - t);
                Color c = Color.Lerp(innerCol, outerCol, t) * (5.2f * alpha);
                c.a = alpha;
                if (mat.HasProperty("_Color")) mat.SetColor("_Color", c);
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", c);
                yield return null;
            }

            if (pillar != null) Destroy(pillar);
            if (mat != null) Destroy(mat);
        }

        private IEnumerator AnimateFireTornadoVortex(GameObject root, Transform anchor, float durationRealtime)
        {
            if (root == null) yield break;

            // 1. 5줄 다층 나선형 화염 회오리 리본(백열 코어 -> 황금 -> 주황 -> 심홍 -> 외곽 플라즈마)
            const int ribbonCount = 5;
            const int segs = 36;
            LineRenderer[] ribbons = new LineRenderer[ribbonCount];
            Material[] ribbonMats = new Material[ribbonCount];
            Color[] ribbonColors =
            {
                new Color(1.0f, 0.98f, 0.72f, 1f), // 0: 백열 태양 코어
                new Color(1.0f, 0.86f, 0.18f, 1f), // 1: 눈부신 황금 화염
                new Color(1.0f, 0.46f, 0.04f, 1f), // 2: 맹렬한 태양 주황 불길
                new Color(1.0f, 0.16f, 0.02f, 1f), // 3: 심홍 인페르노 홍염
                new Color(1.0f, 0.30f, 0.10f, 1f)  // 4: 외곽 폭염 회오리 채찍
            };

            for (int r = 0; r < ribbonCount; r++)
            {
                GameObject rObj = new GameObject("FlameRibbon_" + r);
                rObj.transform.SetParent(root.transform, false);
                LineRenderer lr = rObj.AddComponent<LineRenderer>();
                lr.useWorldSpace = false;
                lr.positionCount = segs;
                lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                lr.startWidth = 0.14f + r * 0.045f;
                lr.endWidth = 0.44f + r * 0.10f;
                Material mat = MaterialHelper.CreateAdditiveVfxMaterial(ribbonColors[r], 5.4f);
                lr.sharedMaterial = mat;
                ribbons[r] = lr;
                ribbonMats[r] = mat;
            }

            // 1-B. 회오리 내부를 채우는 반투명 가산 발광 화염 기둥 코어 (볼륨감 극대화!)
            GameObject corePillar = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            corePillar.name = "FireTornadoCoreGlow";
            Destroy(corePillar.GetComponent<Collider>());
            corePillar.transform.SetParent(root.transform, false);
            Material coreMat = MaterialHelper.CreateAdditiveVfxMaterial(new Color(1.0f, 0.42f, 0.04f, 0.45f), 2.4f);
            Renderer coreRend = corePillar.GetComponent<Renderer>();
            coreRend.sharedMaterial = coreMat;
            coreRend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // 1-C. 회오리 외곽에서 번쩍이며 치솟는 3줄 황금 화염 플라즈마 번개 아크!
            const int arcCount = 3;
            const int arcSegs = 12;
            LineRenderer[] fireArcs = new LineRenderer[arcCount];
            Material arcMat = MaterialHelper.CreateAdditiveVfxMaterial(new Color(1.0f, 0.94f, 0.42f, 1f), 6.2f);
            for (int a = 0; a < arcCount; a++)
            {
                GameObject aObj = new GameObject("FirePlasmaArc_" + a);
                aObj.transform.SetParent(root.transform, false);
                LineRenderer alr = aObj.AddComponent<LineRenderer>();
                alr.useWorldSpace = false;
                alr.positionCount = arcSegs;
                alr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                alr.startWidth = 0.08f;
                alr.endWidth = 0.16f;
                alr.sharedMaterial = arcMat;
                fireArcs[a] = alr;
            }

            // 2. 바닥에서 공중으로 솟구치는 5개의 대형 화염 회오리 링 + 바닥 2중 용암 마법진 링
            const int ringCount = 5;
            Transform[] fireRings = new Transform[ringCount];
            Material ringMat = MaterialHelper.CreateAdditiveVfxMaterial(new Color(1.0f, 0.58f, 0.08f, 0.95f), 5.2f, useRing: true);
            for (int i = 0; i < ringCount; i++)
            {
                GameObject ringGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
                ringGo.name = "FireVortexRing_" + i;
                Destroy(ringGo.GetComponent<Collider>());
                ringGo.transform.SetParent(root.transform, false);
                ringGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                Renderer rend = ringGo.GetComponent<Renderer>();
                rend.sharedMaterial = ringMat;
                rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

                GameObject back = GameObject.CreatePrimitive(PrimitiveType.Quad);
                Destroy(back.GetComponent<Collider>());
                back.transform.SetParent(ringGo.transform, false);
                back.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                Renderer bRend = back.GetComponent<Renderer>();
                bRend.sharedMaterial = ringMat;
                bRend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

                fireRings[i] = ringGo.transform;
            }

            Material groundRingMat = MaterialHelper.CreateAdditiveVfxMaterial(new Color(1.0f, 0.30f, 0.03f, 0.96f), 5.6f, useRing: true);
            Transform[] groundRings = new Transform[2];
            for (int g = 0; g < 2; g++)
            {
                GameObject grGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
                grGo.name = "FireGroundMagmaRing_" + g;
                Destroy(grGo.GetComponent<Collider>());
                grGo.transform.SetParent(root.transform, false);
                grGo.transform.localPosition = new Vector3(0f, 0.08f + g * 0.03f, 0f);
                grGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                Renderer gRend = grGo.GetComponent<Renderer>();
                gRend.sharedMaterial = groundRingMat;
                gRend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                groundRings[g] = grGo.transform;
            }

            // 3. 2배 강화된 소용돌이 불꽃·불티 파티클 폭풍 + 외곽 황금 스파크 분수
            GameObject psGo = new GameObject("FireTornadoEmbers");
            psGo.transform.SetParent(root.transform, false);
            ParticleSystem ps = psGo.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.duration = durationRealtime;
            main.loop = true;
            main.useUnscaledTime = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.62f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(4.8f, 10.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.28f, 0.78f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1.0f, 0.96f, 0.35f, 1f), new Color(1.0f, 0.18f, 0.02f, 1f));
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.maxParticles = 480;

            var emission = ps.emission;
            emission.rateOverTime = 340f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 30f;
            shape.radius = 0.68f;
            psGo.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);

            var velOverLife = ps.velocityOverLifetime;
            velOverLife.enabled = true;
            velOverLife.orbitalY = new ParticleSystem.MinMaxCurve(14.5f);
            velOverLife.radial = new ParticleSystem.MinMaxCurve(0.62f);

            var sizeOverLife = ps.sizeOverLifetime;
            sizeOverLife.enabled = true;
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1.05f, 1f, 0.08f));

            Material emberMat = MaterialHelper.CreateAdditiveVfxMaterial(new Color(1.0f, 0.56f, 0.08f, 1f), 4.8f);
            ParticleSystemRenderer psr = psGo.GetComponent<ParticleSystemRenderer>();
            psr.sharedMaterial = emberMat;
            psr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ps.Play();

            // 3-B. 사방으로 튀어오르는 눈부신 황금 불똥 스파크 시스템
            GameObject sparkGo = new GameObject("FireTornadoSparks");
            sparkGo.transform.SetParent(root.transform, false);
            ParticleSystem sparkPs = sparkGo.AddComponent<ParticleSystem>();
            sparkPs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var sMain = sparkPs.main;
            sMain.duration = durationRealtime;
            sMain.loop = true;
            sMain.useUnscaledTime = true;
            sMain.startLifetime = new ParticleSystem.MinMaxCurve(0.22f, 0.48f);
            sMain.startSpeed = new ParticleSystem.MinMaxCurve(6.5f, 13.5f);
            sMain.startSize = new ParticleSystem.MinMaxCurve(0.10f, 0.26f);
            sMain.startColor = new ParticleSystem.MinMaxGradient(new Color(1.0f, 1.0f, 0.72f, 1f), new Color(1.0f, 0.68f, 0.08f, 1f));
            sMain.simulationSpace = ParticleSystemSimulationSpace.Local;
            sMain.maxParticles = 260;

            var sEmit = sparkPs.emission;
            sEmit.rateOverTime = 180f;

            var sShape = sparkPs.shape;
            sShape.shapeType = ParticleSystemShapeType.Cone;
            sShape.angle = 44f;
            sShape.radius = 0.85f;
            sparkGo.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);

            Material sparkMat = MaterialHelper.CreateAdditiveVfxMaterial(new Color(1.0f, 0.94f, 0.36f, 1f), 6.0f);
            ParticleSystemRenderer sPsr = sparkGo.GetComponent<ParticleSystemRenderer>();
            sPsr.sharedMaterial = sparkMat;
            sPsr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            sparkPs.Play();

            // 4. 선수와 잔디를 강렬하게 물들이는 다이나믹 태양 화염 라이트
            GameObject lightGo = new GameObject("FireTornadoLight");
            lightGo.transform.SetParent(root.transform, false);
            lightGo.transform.localPosition = Vector3.up * 2.2f;
            Light fireLight = lightGo.AddComponent<Light>();
            fireLight.type = LightType.Point;
            fireLight.color = new Color(1.0f, 0.46f, 0.06f);
            fireLight.intensity = 13.5f;
            fireLight.range = 16.0f;
            fireLight.shadows = LightShadows.None;

            float elapsed = 0f;
            while (elapsed < durationRealtime && root != null)
            {
                float udt = Time.unscaledDeltaTime;
                elapsed += udt;
                float norm = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, durationRealtime));

                if (anchor != null)
                {
                    Vector3 ap = anchor.position;
                    root.transform.position = new Vector3(ap.x, 0f, ap.z);
                }

                float fadeIn = Mathf.Clamp01(norm / 0.12f);
                float fadeOut = norm > 0.78f ? Mathf.Clamp01((1f - norm) / 0.22f) : 1f;
                float intensity = fadeIn * fadeOut;
                float heightGrow = Mathf.Lerp(0.42f, 1.0f, Mathf.Clamp01(norm / 0.22f));
                float spinAngle = elapsed * 16.5f;

                // 5줄 화염 회오리 리본 업데이트
                for (int r = 0; r < ribbonCount; r++)
                {
                    float phaseOff = r * (Mathf.PI * 2f / ribbonCount);
                    float dirSign = (r == 4) ? -1.15f : 1f;
                    for (int s = 0; s < segs; s++)
                    {
                        float h01 = s / (float)(segs - 1);
                        float y = 0.08f + h01 * 4.65f * heightGrow;
                        float radius = Mathf.Lerp(0.38f, 2.25f, Mathf.Pow(h01, 0.82f)) + r * 0.14f;
                        float ang = spinAngle * dirSign + phaseOff + h01 * Mathf.PI * 5.2f;
                        float wobble = Mathf.Sin(elapsed * 26f + h01 * 11f + r * 1.7f) * 0.12f;
                        ribbons[r].SetPosition(s, new Vector3(Mathf.Cos(ang) * (radius + wobble), y, Mathf.Sin(ang) * (radius + wobble)));
                    }

                    Color c = ribbonColors[r] * (5.4f * intensity);
                    c.a = intensity;
                    if (ribbonMats[r].HasProperty("_Color")) ribbonMats[r].SetColor("_Color", c);
                    if (ribbonMats[r].HasProperty("_BaseColor")) ribbonMats[r].SetColor("_BaseColor", c);
                }

                // 내부 발광 코어 기둥 맥동
                float corePulse = 1f + Mathf.Sin(elapsed * 32f) * 0.14f;
                float coreH = 2.15f * heightGrow;
                corePillar.transform.localPosition = new Vector3(0f, coreH, 0f);
                corePillar.transform.localScale = new Vector3(0.95f * corePulse, coreH, 0.95f * corePulse);
                corePillar.transform.localRotation = Quaternion.Euler(0f, elapsed * 360f, 0f);
                Color coreCol = new Color(1.0f, 0.44f, 0.04f, 0.34f * intensity) * (2.2f * intensity);
                coreCol.a = 0.34f * intensity;
                if (coreMat.HasProperty("_Color")) coreMat.SetColor("_Color", coreCol);
                if (coreMat.HasProperty("_BaseColor")) coreMat.SetColor("_BaseColor", coreCol);

                // 3줄 플라즈마 화염 번개 아크
                for (int a = 0; a < arcCount; a++)
                {
                    float baseAng = spinAngle * 0.85f + a * (Mathf.PI * 2f / arcCount);
                    for (int s = 0; s < arcSegs; s++)
                    {
                        float h01 = s / (float)(arcSegs - 1);
                        float y = 0.15f + h01 * 4.40f * heightGrow;
                        float rad = Mathf.Lerp(0.65f, 2.55f, h01);
                        float ang = baseAng + h01 * Mathf.PI * 2.4f;
                        float jit = (s == 0 || s == arcSegs - 1) ? 0f : 0.28f;
                        Vector3 p = new Vector3(
                            Mathf.Cos(ang) * rad + UnityEngine.Random.Range(-jit, jit),
                            y + UnityEngine.Random.Range(-jit * 0.35f, jit * 0.35f),
                            Mathf.Sin(ang) * rad + UnityEngine.Random.Range(-jit, jit));
                        fireArcs[a].SetPosition(s, p);
                    }
                }
                Color aCol = new Color(1.0f, 0.94f, 0.42f, intensity) * (6.0f * intensity);
                aCol.a = intensity;
                if (arcMat.HasProperty("_Color")) arcMat.SetColor("_Color", aCol);
                if (arcMat.HasProperty("_BaseColor")) arcMat.SetColor("_BaseColor", aCol);

                // 5개 상승 화염 링
                for (int i = 0; i < ringCount; i++)
                {
                    float cycle = Mathf.Repeat(elapsed * 2.45f + i / (float)ringCount, 1f);
                    float ringY = 0.16f + cycle * 4.25f * heightGrow;
                    float ringScale = Mathf.Lerp(1.25f, 4.65f, cycle);
                    fireRings[i].localPosition = new Vector3(0f, ringY, 0f);
                    fireRings[i].localScale = new Vector3(ringScale, ringScale, 1f);
                    fireRings[i].localRotation = Quaternion.Euler(90f, elapsed * 520f + i * 72f, 0f);
                }

                // 2중 바닥 용암 링 맥동
                float gPulse = 1f + Mathf.Sin(elapsed * 24f) * 0.10f;
                groundRings[0].localScale = new Vector3(3.6f * gPulse, 3.6f * gPulse, 1f);
                groundRings[0].localRotation = Quaternion.Euler(90f, elapsed * 240f, 0f);
                groundRings[1].localScale = new Vector3(5.4f * gPulse, 5.4f * gPulse, 1f);
                groundRings[1].localRotation = Quaternion.Euler(90f, -elapsed * 180f, 0f);

                Color rCol = new Color(1.0f, 0.58f, 0.08f, intensity) * (5.0f * intensity);
                rCol.a = intensity;
                if (ringMat.HasProperty("_Color")) ringMat.SetColor("_Color", rCol);
                if (ringMat.HasProperty("_BaseColor")) ringMat.SetColor("_BaseColor", rCol);

                Color gCol = new Color(1.0f, 0.30f, 0.03f, intensity) * (5.4f * intensity);
                gCol.a = intensity;
                if (groundRingMat.HasProperty("_Color")) groundRingMat.SetColor("_Color", gCol);
                if (groundRingMat.HasProperty("_BaseColor")) groundRingMat.SetColor("_BaseColor", gCol);

                fireLight.intensity = (12.5f + Mathf.Sin(elapsed * 42f) * 3.0f) * intensity;
                yield return null;
            }

            if (root != null)
                Destroy(root);
            for (int r = 0; r < ribbonMats.Length; r++)
                if (ribbonMats[r] != null) Destroy(ribbonMats[r]);
            if (coreMat != null) Destroy(coreMat);
            if (arcMat != null) Destroy(arcMat);
            if (ringMat != null) Destroy(ringMat);
            if (groundRingMat != null) Destroy(groundRingMat);
            if (emberMat != null) Destroy(emberMat);
            if (sparkMat != null) Destroy(sparkMat);
        }

        /// <summary>
        /// 썬더일레븐 골키퍼 필살기 '갓 핸드(God Hand)' 거대 3D 황금 손바닥 생성!
        /// 손바닥 + 5개의 관절 손가락이 펼쳐지며 소환되고, 슈팅 충돌 순간 손가락을 오므려 공을 완전히 막아냅니다.
        /// </summary>
        public GameObject SpawnGodHand3D(Vector3 palmWorldPos, Vector3 faceDir, float durationRealtime = 2.25f)
        {
            RecordVfxEvent(new RecordedVfxEvent
            {
                kind = ReplayVfxKind.GodHand,
                posA = palmWorldPos,
                dir = faceDir,
                duration = durationRealtime
            });
            GameObject root = new GameObject("GodHandGiant3D");
            root.transform.position = palmWorldPos;
            Vector3 dir = faceDir.sqrMagnitude > 0.001f ? faceDir.normalized : Vector3.right;
            root.transform.rotation = Quaternion.LookRotation(dir, Vector3.up);

            StartCoroutine(AnimateGodHand3D(root, durationRealtime));
            return root;
        }

        public void TriggerGodHandImpactVfx(Vector3 palmPos, Vector3 faceDir)
        {
            Color goldCore = new Color(1.0f, 0.86f, 0.18f, 0.98f);
            Color goldBright = new Color(1.0f, 0.98f, 0.72f, 1.0f);
            Color amberEdge = new Color(1.0f, 0.56f, 0.06f, 0.95f);

            StartCoroutine(SpawnShockwaveRing(palmPos, faceDir, goldCore, goldBright, 2.0f));
            StartCoroutine(SpawnShockwaveRing(palmPos + faceDir * 0.25f, faceDir, amberEdge, goldCore, 1.45f));
            SpawnImpactBurstParticles(palmPos, faceDir, goldCore, goldBright, 115);
            StartCoroutine(SpawnLaserArcBolts(palmPos, faceDir, goldBright, amberEdge, straightLaserBeam: false));
        }

        private static GameObject CreateGodHandPart(PrimitiveType type, string name, Transform parent, Vector3 localPos, Vector3 localScale, Quaternion localRot, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.transform.localScale = localScale;
            Renderer r = go.GetComponent<Renderer>();
            if (r != null)
            {
                r.sharedMaterial = mat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            return go;
        }

        private IEnumerator AnimateGodHand3D(GameObject root, float durationRealtime)
        {
            if (root == null) yield break;

            Color goldMain = new Color(1.0f, 0.78f, 0.12f, 0.94f);
            Color goldCore = new Color(1.0f, 0.96f, 0.62f, 1.0f);
            Color amberRim = new Color(1.0f, 0.52f, 0.05f, 0.90f);

            Material matGold = MaterialHelper.CreateHdrUnlitMaterial(goldMain, 2.9f);
            Material matCore = MaterialHelper.CreateHdrUnlitMaterial(goldCore, 3.8f);
            Material matRing = MaterialHelper.CreateAdditiveVfxMaterial(goldMain, 4.4f, useRing: true);

            // 손 전체를 감싸는 스케일/흔들림 피벗
            Transform handPivot = new GameObject("HandPivot").transform;
            handPivot.SetParent(root.transform, false);

            // 1. 손목 에너지 커프 + 넓고 웅장한 황금 손바닥(Palm) + 중앙 황금 코어
            CreateGodHandPart(PrimitiveType.Cylinder, "WristEnergyBase", handPivot,
                new Vector3(0f, -1.08f, -0.05f), new Vector3(0.95f, 0.34f, 0.44f), Quaternion.identity, matGold);
            CreateGodHandPart(PrimitiveType.Cube, "PalmMain", handPivot,
                new Vector3(0f, -0.08f, 0f), new Vector3(1.62f, 1.60f, 0.36f), Quaternion.identity, matGold);
            CreateGodHandPart(PrimitiveType.Sphere, "PalmContour", handPivot,
                new Vector3(0f, -0.10f, 0.02f), new Vector3(1.80f, 1.72f, 0.46f), Quaternion.identity, matGold);
            CreateGodHandPart(PrimitiveType.Sphere, "PalmBrightCore", handPivot,
                new Vector3(0f, 0.0f, 0.16f), new Vector3(0.92f, 0.92f, 0.28f), Quaternion.identity, matCore);

            // 2. 5개의 황금 손가락 (엄지 + 검지/중지/약지/소지) — 충돌 시 공을 감싸 쥐듯 안쪽으로 굽혀짐!
            Transform[] fingerPivots = new Transform[5];
            Quaternion[] fingerBaseRots = new Quaternion[5];

            // 엄지 (좌측 측면에서 바깥으로 뻗어나감)
            Transform thumbPivot = new GameObject("ThumbPivot").transform;
            thumbPivot.SetParent(handPivot, false);
            thumbPivot.localPosition = new Vector3(-0.84f, -0.34f, 0.06f);
            fingerBaseRots[0] = Quaternion.Euler(0f, -14f, 48f);
            thumbPivot.localRotation = fingerBaseRots[0];
            CreateGodHandPart(PrimitiveType.Capsule, "ThumbProx", thumbPivot,
                new Vector3(0f, 0.42f, 0f), new Vector3(0.36f, 0.46f, 0.34f), Quaternion.identity, matGold);
            CreateGodHandPart(PrimitiveType.Sphere, "ThumbTip", thumbPivot,
                new Vector3(0f, 0.86f, 0.04f), new Vector3(0.32f, 0.36f, 0.30f), Quaternion.identity, matCore);
            fingerPivots[0] = thumbPivot;

            // 검지 / 중지 / 약지 / 소지
            float[] fingerX = { -0.58f, -0.19f, 0.21f, 0.58f };
            float[] fingerY = { 0.68f, 0.75f, 0.70f, 0.58f };
            float[] fingerLen = { 1.12f, 1.32f, 1.18f, 0.94f };
            float[] fingerSpreadZ = { 10f, 3f, -4f, -13f };

            for (int f = 0; f < 4; f++)
            {
                Transform fPivot = new GameObject("FingerPivot_" + f).transform;
                fPivot.SetParent(handPivot, false);
                fPivot.localPosition = new Vector3(fingerX[f], fingerY[f], 0.02f);
                fingerBaseRots[f + 1] = Quaternion.Euler(0f, 0f, fingerSpreadZ[f]);
                fPivot.localRotation = fingerBaseRots[f + 1];

                float len = fingerLen[f];
                CreateGodHandPart(PrimitiveType.Capsule, "FingerSeg1_" + f, fPivot,
                    new Vector3(0f, len * 0.42f, 0f), new Vector3(0.30f, len * 0.48f, 0.30f), Quaternion.identity, matGold);
                CreateGodHandPart(PrimitiveType.Sphere, "FingerTip_" + f, fPivot,
                    new Vector3(0f, len * 0.92f, 0.03f), new Vector3(0.27f, 0.32f, 0.27f), Quaternion.identity, matCore);
                fingerPivots[f + 1] = fPivot;
            }

            // 3. 손바닥 뒤에서 퍼져나가는 2중 황금 후광 링
            Transform[] haloRings = new Transform[2];
            for (int i = 0; i < 2; i++)
            {
                GameObject ringGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
                ringGo.name = "GodHandHalo_" + i;
                Destroy(ringGo.GetComponent<Collider>());
                ringGo.transform.SetParent(root.transform, false);
                ringGo.transform.localPosition = new Vector3(0f, 0.1f, -0.22f - i * 0.15f);
                Renderer r = ringGo.GetComponent<Renderer>();
                r.sharedMaterial = matRing;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

                GameObject back = GameObject.CreatePrimitive(PrimitiveType.Quad);
                Destroy(back.GetComponent<Collider>());
                back.transform.SetParent(ringGo.transform, false);
                back.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                Renderer br = back.GetComponent<Renderer>();
                br.sharedMaterial = matRing;
                br.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                haloRings[i] = ringGo.transform;
            }

            // 4. 찬란한 황금 오라 입자 파티클
            GameObject psGo = new GameObject("GodHandGoldenAura");
            psGo.transform.SetParent(root.transform, false);
            ParticleSystem ps = psGo.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.duration = durationRealtime;
            main.loop = true;
            main.useUnscaledTime = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.55f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.8f, 5.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.45f);
            main.startColor = new ParticleSystem.MinMaxGradient(goldCore, amberRim);
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.maxParticles = 180;

            var emission = ps.emission;
            emission.rateOverTime = 120f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 1.25f;

            var sizeOverLife = ps.sizeOverLifetime;
            sizeOverLife.enabled = true;
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));

            Material sparkMat = MaterialHelper.CreateAdditiveVfxMaterial(goldCore, 4.0f);
            ParticleSystemRenderer psr = psGo.GetComponent<ParticleSystemRenderer>();
            psr.sharedMaterial = sparkMat;
            psr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ps.Play();

            // 5. 페널티 박스를 황금빛으로 물들이는 천상 조명
            GameObject lightGo = new GameObject("GodHandLight");
            lightGo.transform.SetParent(root.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 0.3f, 0.8f);
            Light godLight = lightGo.AddComponent<Light>();
            godLight.type = LightType.Point;
            godLight.color = new Color(1.0f, 0.84f, 0.24f);
            godLight.intensity = 12f;
            godLight.range = 15f;
            godLight.shadows = LightShadows.None;

            float elapsed = 0f;
            while (elapsed < durationRealtime && root != null)
            {
                float udt = Time.unscaledDeltaTime;
                elapsed += udt;
                float norm = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, durationRealtime));

                // 0~0.24: 거대 황금 손바닥 소환 팽창 / 0.24~0.80: 슈팅 저지 + 5손가락 그립 포구 / 0.80~1.0: 찬란하게 소멸
                float appear = Mathf.Clamp01(norm / 0.24f);
                float appearEase = 1f - Mathf.Pow(1f - appear, 3f);
                float fadeOut = norm > 0.80f ? Mathf.Clamp01((1f - norm) / 0.20f) : 1f;
                float scale = Mathf.Lerp(0.16f, 1.24f, appearEase) * Mathf.Lerp(1.26f, 1.0f, fadeOut);
                handPivot.localScale = Vector3.one * scale;

                // 충돌·그립 구간(0.42~0.80) 묵직한 진동 & 5손가락이 공을 완전히 감싸 쥐는 애니메이션!
                float grip01 = Mathf.Clamp01((norm - 0.44f) / 0.26f);
                float tremor = (norm >= 0.42f && norm <= 0.78f) ? 0.085f * (1f - (norm - 0.42f) / 0.36f) : 0f;
                handPivot.localPosition = tremor > 0f ? Random.insideUnitSphere * tremor : Vector3.zero;

                for (int f = 0; f < 5; f++)
                {
                    if (fingerPivots[f] == null) continue;
                    float curlX = f == 0 ? (28f * grip01) : (42f * grip01);
                    float curlY = f == 0 ? (26f * grip01) : 0f;
                    fingerPivots[f].localRotation = fingerBaseRots[f] * Quaternion.Euler(curlX, curlY, 0f);
                }

                for (int i = 0; i < 2; i++)
                {
                    float ringCycle = Mathf.Repeat(elapsed * 1.9f + i * 0.5f, 1f);
                    float rs = Mathf.Lerp(2.2f, 5.4f, ringCycle);
                    haloRings[i].localScale = new Vector3(rs, rs, 1f);
                    haloRings[i].localRotation = Quaternion.Euler(0f, 0f, elapsed * (i == 0 ? 95f : -125f));
                }

                float glowAlpha = appearEase * fadeOut;
                Color cGold = goldMain * (2.9f * glowAlpha);
                cGold.a = glowAlpha;
                if (matGold.HasProperty("_BaseColor")) matGold.SetColor("_BaseColor", cGold);
                if (matGold.HasProperty("_Color")) matGold.SetColor("_Color", cGold);

                Color cCore = goldCore * (3.8f * glowAlpha);
                cCore.a = glowAlpha;
                if (matCore.HasProperty("_BaseColor")) matCore.SetColor("_BaseColor", cCore);
                if (matCore.HasProperty("_Color")) matCore.SetColor("_Color", cCore);

                Color cRing = goldMain * (4.2f * glowAlpha);
                cRing.a = glowAlpha;
                if (matRing.HasProperty("_BaseColor")) matRing.SetColor("_BaseColor", cRing);
                if (matRing.HasProperty("_Color")) matRing.SetColor("_Color", cRing);

                godLight.intensity = 12.5f * glowAlpha;
                yield return null;
            }

            if (root != null) Destroy(root);
            if (matGold != null) Destroy(matGold);
            if (matCore != null) Destroy(matCore);
            if (matRing != null) Destroy(matRing);
            if (sparkMat != null) Destroy(sparkMat);
        }

        public void StopBallAura()
        {
            if (_ballAuraRoot == null) return;
            if (_flightParticles != null) _flightParticles.Stop();
            if (_mainTrail != null) _mainTrail.emitting = false;
            if (_spiralTrail != null) _spiralTrail.emitting = false;
            _ballAuraRoot.SetActive(false);
        }

        private void AttachFlightAura(SoccerBall ball, ImpactVfxType vfxType, Color coreCol, Color trailCol, Color accentCol, bool isAcrobatic)
        {
            _trackedBall = ball;
            EnsureBallAuraCreated();

            _ballAuraRoot.transform.position = ball.transform.position;
            _ballAuraRoot.SetActive(true);
            _auraTimer = 2.4f;

            // 코어 에너지 구체
            _coreRenderer.sharedMaterial = MaterialHelper.CreateAdditiveVfxMaterial(coreCol, isAcrobatic ? 4.2f : 3.0f);
            _coreRenderer.transform.localScale = Vector3.one * (isAcrobatic ? 0.82f : 0.64f);

            // 메인 리본 트레일 (레이저는 날카롭고 쨍하게, 불꽃은 풍성하게!)
            bool isLaser = vfxType == ImpactVfxType.NeonLaser;
            _mainTrail.Clear();
            _mainTrail.time = isAcrobatic ? 0.42f : 0.30f;
            _mainTrail.startWidth = isLaser ? 0.36f : (isAcrobatic ? 0.62f : 0.48f);
            _mainTrail.endWidth = 0.02f;
            _mainTrail.sharedMaterial = MaterialHelper.CreateAdditiveVfxMaterial(trailCol, isLaser ? 5.0f : 3.6f);
            Gradient g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(accentCol, 0f), new GradientColorKey(trailCol, 0.45f), new GradientColorKey(coreCol, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.5f), new GradientAlphaKey(0f, 1f) }
            );
            _mainTrail.colorGradient = g;
            _mainTrail.emitting = true;

            // 나선형 보조 레이저/화염 궤적
            _spiralTrail.Clear();
            _spiralTrail.time = 0.28f;
            _spiralTrail.startWidth = isAcrobatic ? 0.18f : 0.12f;
            _spiralTrail.endWidth = 0.0f;
            _spiralTrail.sharedMaterial = MaterialHelper.CreateAdditiveVfxMaterial(accentCol, 4.2f);
            _spiralTrail.emitting = true;

            // 비행 중 뿜어져 나오는 불티/플라즈마 파티클
            var main = _flightParticles.main;
            main.startColor = new ParticleSystem.MinMaxGradient(accentCol, coreCol);
            main.startSize = isLaser ? new ParticleSystem.MinMaxCurve(0.08f, 0.22f) : new ParticleSystem.MinMaxCurve(0.18f, 0.45f);
            _flightParticles.GetComponent<ParticleSystemRenderer>().sharedMaterial =
                MaterialHelper.CreateAdditiveVfxMaterial(coreCol, 3.2f);
            _flightParticles.Clear();
            _flightParticles.Play();

            // 잔디 위를 실시간으로 비추는 다이나믹 라이트
            _ballLight.color = Color.Lerp(coreCol, accentCol, 0.35f);
            _ballLight.intensity = isAcrobatic ? 7.5f : 5.0f;
            _ballLight.range = isAcrobatic ? 9.5f : 6.5f;
        }

        private void EnsureBallAuraCreated()
        {
            if (_ballAuraRoot != null) return;

            _ballAuraRoot = new GameObject("BallSuperAura");
            _ballAuraRoot.transform.SetParent(transform, false);

            GameObject coreSphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            coreSphere.name = "EnergyCore";
            Destroy(coreSphere.GetComponent<Collider>());
            coreSphere.transform.SetParent(_ballAuraRoot.transform, false);
            _coreRenderer = coreSphere.GetComponent<Renderer>();

            GameObject trailObj = new GameObject("MainTrail");
            trailObj.transform.SetParent(_ballAuraRoot.transform, false);
            _mainTrail = trailObj.AddComponent<TrailRenderer>();
            _mainTrail.minVertexDistance = 0.05f;
            _mainTrail.numCornerVertices = 4;
            _mainTrail.numCapVertices = 4;
            _mainTrail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            _spiralPivot = new GameObject("SpiralPivot").transform;
            _spiralPivot.SetParent(_ballAuraRoot.transform, false);
            GameObject spiralTip = new GameObject("SpiralTip");
            spiralTip.transform.SetParent(_spiralPivot, false);
            spiralTip.transform.localPosition = new Vector3(0.28f, 0f, 0f);
            _spiralTrail = spiralTip.AddComponent<TrailRenderer>();
            _spiralTrail.minVertexDistance = 0.04f;
            _spiralTrail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            GameObject psObj = new GameObject("FlightEmbers");
            psObj.transform.SetParent(_ballAuraRoot.transform, false);
            _flightParticles = psObj.AddComponent<ParticleSystem>();
            var main = _flightParticles.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.18f, 0.38f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 2.8f);
            main.maxParticles = 200;

            var emission = _flightParticles.emission;
            emission.rateOverTime = 95f;

            var shape = _flightParticles.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.22f;

            var sizeOverLifetime = _flightParticles.sizeOverLifetime;
            sizeOverLifetime.enabled = true;
            sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));

            GameObject lightObj = new GameObject("BallGlowLight");
            lightObj.transform.SetParent(_ballAuraRoot.transform, false);
            _ballLight = lightObj.AddComponent<Light>();
            _ballLight.type = LightType.Point;
            _ballLight.shadows = LightShadows.None;
        }

        private IEnumerator SpawnShockwaveRing(Vector3 pos, Vector3 dir, Color c1, Color c2, float scaleMult)
        {
            GameObject ring = GameObject.CreatePrimitive(PrimitiveType.Quad);
            ring.name = "ImpactShockwave";
            Destroy(ring.GetComponent<Collider>());
            ring.transform.position = pos;
            if (dir.sqrMagnitude > 0.001f)
                ring.transform.rotation = Quaternion.LookRotation(dir.normalized);

            Material mat = MaterialHelper.CreateAdditiveVfxMaterial(Color.Lerp(c1, c2, 0.5f), 4.5f, useRing: true);
            Renderer rend = ring.GetComponent<Renderer>();
            rend.sharedMaterial = mat;
            rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // 양면 보이도록 반대면 쿼드 추가
            GameObject backQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(backQuad.GetComponent<Collider>());
            backQuad.transform.SetParent(ring.transform, false);
            backQuad.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            backQuad.GetComponent<Renderer>().sharedMaterial = mat;

            float duration = 0.28f;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float s = Mathf.Lerp(0.35f, 3.3f * scaleMult, 1f - Mathf.Pow(1f - t, 3f));
                ring.transform.localScale = new Vector3(s, s, 1f);

                Color fade = Color.Lerp(c2, c1, t) * Mathf.Lerp(4.5f, 0f, t);
                fade.a = 1f - t;
                if (mat.HasProperty("_Color")) mat.SetColor("_Color", fade);
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", fade);
                yield return null;
            }

            Destroy(ring);
            Destroy(mat);
        }

        private void SpawnImpactBurstParticles(Vector3 pos, Vector3 shotDir, Color c1, Color c2, int count)
        {
            GameObject burstObj = new GameObject("FootImpactBurst");
            burstObj.transform.position = pos;
            if (shotDir.sqrMagnitude > 0.01f)
                burstObj.transform.rotation = Quaternion.LookRotation(shotDir.normalized);

            ParticleSystem ps = burstObj.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.duration = 0.5f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.18f, 0.48f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(4f, 16f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.36f);
            main.startColor = new ParticleSystem.MinMaxGradient(c1, c2);
            main.gravityModifier = 0.4f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 42f;
            shape.radius = 0.15f;

            var sizeOverLife = ps.sizeOverLifetime;
            sizeOverLife.enabled = true;
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));

            ParticleSystemRenderer psr = burstObj.GetComponent<ParticleSystemRenderer>();
            Material burstMat = MaterialHelper.CreateAdditiveVfxMaterial(c2, 4.0f);
            psr.sharedMaterial = burstMat;
            psr.renderMode = ParticleSystemRenderMode.Stretch;
            psr.velocityScale = 0.05f;
            psr.lengthScale = 2.2f;

            ps.Play();
            Destroy(burstObj, 1.0f);
            Destroy(burstMat, 1.05f);
        }

        private IEnumerator SpawnLaserArcBolts(Vector3 origin, Vector3 shotDir, Color boltColor, Color coreColor, bool straightLaserBeam)
        {
            int boltCount = straightLaserBeam ? 3 : 4;
            GameObject container = new GameObject("ImpactLaserBolts");
            LineRenderer[] lines = new LineRenderer[boltCount];
            Material mat = MaterialHelper.CreateAdditiveVfxMaterial(boltColor, 5.2f);

            Vector3 dir = shotDir.sqrMagnitude > 0.01f ? shotDir.normalized : Vector3.right;

            for (int i = 0; i < boltCount; i++)
            {
                GameObject child = new GameObject("Bolt" + i);
                child.transform.SetParent(container.transform, false);
                LineRenderer lr = child.AddComponent<LineRenderer>();
                lr.sharedMaterial = mat;
                lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                lr.startWidth = straightLaserBeam && i == 0 ? 0.24f : 0.09f;
                lr.endWidth = 0.01f;

                int segs = straightLaserBeam && i == 0 ? 2 : 7;
                lr.positionCount = segs;

                if (segs == 2)
                {
                    // 발끝에서 뻗어나가는 일직선 섬광 레이저 빔!
                    lr.SetPosition(0, origin - dir * 0.4f);
                    lr.SetPosition(1, origin + dir * 7.5f);
                }
                else
                {
                    Vector3 end = origin + Quaternion.Euler(Random.Range(-35f, 35f), Random.Range(-35f, 35f), 0f) * (dir * Random.Range(1.8f, 3.6f));
                    for (int s = 0; s < segs; s++)
                    {
                        float t = s / (float)(segs - 1);
                        Vector3 pt = Vector3.Lerp(origin, end, t);
                        if (s > 0 && s < segs - 1)
                            pt += Random.insideUnitSphere * 0.26f;
                        lr.SetPosition(s, pt);
                    }
                }
                lines[i] = lr;
            }

            float dur = 0.22f;
            float elapsed = 0f;
            while (elapsed < dur)
            {
                elapsed += Time.unscaledDeltaTime;
                float alpha = 1f - Mathf.Clamp01(elapsed / dur);
                Color c = Color.Lerp(coreColor, boltColor, alpha) * (4.8f * alpha);
                c.a = alpha;
                if (mat.HasProperty("_Color")) mat.SetColor("_Color", c);
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", c);
                yield return null;
            }

            Destroy(container);
            Destroy(mat);
        }

        #region 22-Player Inazuma Eleven Hissatsu 3D VFX

        /// <summary>
        /// 돈나룸마 전용 '마신 더 핸드(Majin The Hand)': 등 뒤에서 웅장한 거대 황금 마신 상반신과 거대 오른손이 강림!
        /// </summary>
        public GameObject SpawnMajinTheHand3D(Vector3 keeperPos, Vector3 faceDir, float durationRealtime = 1.75f)
        {
            RecordVfxEvent(new RecordedVfxEvent
            {
                kind = ReplayVfxKind.MajinTheHand,
                posA = keeperPos,
                dir = faceDir,
                duration = durationRealtime
            });
            Vector3 dir = faceDir.sqrMagnitude > 0.001f ? faceDir.normalized : Vector3.right;
            GameObject root = new GameObject("MajinTheHand3D");
            root.transform.position = keeperPos;
            root.transform.rotation = Quaternion.LookRotation(dir, Vector3.up);
            StartCoroutine(AnimateMajinTheHand3D(root, durationRealtime));
            return root;
        }

        private IEnumerator AnimateMajinTheHand3D(GameObject root, float durationRealtime)
        {
            if (root == null) yield break;

            Color goldMain = new Color(1.0f, 0.72f, 0.10f, 0.94f);
            Color goldCore = new Color(1.0f, 0.96f, 0.58f, 1.0f);
            Color crimsonEye = new Color(1.0f, 0.22f, 0.10f, 1.0f);

            Material matGold = MaterialHelper.CreateHdrUnlitMaterial(goldMain, 2.8f);
            Material matCore = MaterialHelper.CreateHdrUnlitMaterial(goldCore, 3.8f);
            Material matEye = MaterialHelper.CreateHdrUnlitMaterial(crimsonEye, 4.2f);

            Transform pivot = new GameObject("MajinPivot").transform;
            pivot.SetParent(root.transform, false);

            // 거대한 마신 상반신 + 머리 + 뿔 + 두 눈 + 앞으로 뻗은 거대 오른손바닥!
            CreateGodHandPart(PrimitiveType.Cube, "MajinTorso", pivot,
                new Vector3(0f, 2.95f, -0.75f), new Vector3(2.8f, 2.5f, 1.3f), Quaternion.identity, matGold);
            CreateGodHandPart(PrimitiveType.Sphere, "MajinHead", pivot,
                new Vector3(0f, 4.85f, -0.60f), new Vector3(1.55f, 1.70f, 1.45f), Quaternion.identity, matGold);
            CreateGodHandPart(PrimitiveType.Capsule, "MajinHornL", pivot,
                new Vector3(-0.78f, 5.55f, -0.55f), new Vector3(0.30f, 0.85f, 0.30f), Quaternion.Euler(0f, 0f, 28f), matCore);
            CreateGodHandPart(PrimitiveType.Capsule, "MajinHornR", pivot,
                new Vector3(0.78f, 5.55f, -0.55f), new Vector3(0.30f, 0.85f, 0.30f), Quaternion.Euler(0f, 0f, -28f), matCore);
            CreateGodHandPart(PrimitiveType.Sphere, "MajinEyeL", pivot,
                new Vector3(-0.34f, 4.92f, 0.08f), new Vector3(0.28f, 0.16f, 0.18f), Quaternion.identity, matEye);
            CreateGodHandPart(PrimitiveType.Sphere, "MajinEyeR", pivot,
                new Vector3(0.34f, 4.92f, 0.08f), new Vector3(0.28f, 0.16f, 0.18f), Quaternion.identity, matEye);
            CreateGodHandPart(PrimitiveType.Sphere, "MajinShoulderL", pivot,
                new Vector3(-1.85f, 3.85f, -0.55f), new Vector3(1.45f, 1.35f, 1.35f), Quaternion.identity, matGold);
            CreateGodHandPart(PrimitiveType.Sphere, "MajinShoulderR", pivot,
                new Vector3(1.85f, 3.85f, -0.55f), new Vector3(1.45f, 1.35f, 1.35f), Quaternion.identity, matGold);

            // 앞으로 내리찍는 거대 마신 오른팔 + 황금 손바닥
            Transform palm = new GameObject("MajinPalm").transform;
            palm.SetParent(pivot, false);
            palm.localPosition = new Vector3(0.0f, 1.45f, 1.65f);
            CreateGodHandPart(PrimitiveType.Cube, "MajinPalmBox", palm,
                Vector3.zero, new Vector3(1.95f, 1.95f, 0.42f), Quaternion.identity, matGold);
            CreateGodHandPart(PrimitiveType.Sphere, "MajinPalmCore", palm,
                new Vector3(0f, 0f, 0.22f), new Vector3(1.15f, 1.15f, 0.32f), Quaternion.identity, matCore);

            float elapsed = 0f;
            while (elapsed < durationRealtime && root != null)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / Mathf.Max(0.1f, durationRealtime));
                float grow = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.25f));
                float fade = t > 0.82f ? Mathf.Lerp(1f, 0f, (t - 0.82f) / 0.18f) : 1f;
                float s = grow * fade;
                pivot.localScale = Vector3.one * Mathf.Max(0.01f, s);
                pivot.localPosition = new Vector3(0f, (1f - grow) * -1.4f + Mathf.Sin(elapsed * 8f) * 0.08f, 0f);
                yield return null;
            }

            if (root != null) Destroy(root);
            Destroy(matGold);
            Destroy(matCore);
            Destroy(matEye);
        }

        /// <summary>
        /// 22명 선수 각각의 고유 썬더일레븐 필살기 초대형 3D 시그니처 이펙트 재생!
        /// </summary>
        public void SpawnHissatsuSkillVfx(
            PlayerHissatsuType skill,
            Transform playerTransform,
            SoccerBall ball,
            Vector3 forwardDir,
            Color themeColor,
            float duration = 1.4f,
            Vector3? overrideOrigin = null)
        {
            if (playerTransform == null) return;
            Vector3 origin = overrideOrigin ?? playerTransform.position;
            Vector3 dir = forwardDir.sqrMagnitude > 0.001f ? forwardDir.normalized : playerTransform.forward;

            RecordVfxEvent(new RecordedVfxEvent
            {
                kind = ReplayVfxKind.HissatsuSkill,
                skill = skill,
                actorTransform = playerTransform,
                ball = ball,
                posA = origin,
                dir = dir,
                color = themeColor,
                duration = duration
            });

            Color bright = Color.Lerp(themeColor, Color.white, 0.50f);

            // 공통 초대형 발동 쇼크웨이브 2연발 + 대규모 버스트 파티클
            StartCoroutine(SpawnShockwaveRing(origin + Vector3.up * 0.9f, dir, themeColor, bright, 2.35f));
            StartCoroutine(SpawnShockwaveRing(origin + Vector3.up * 0.25f, Vector3.up, bright, themeColor, 2.85f));
            SpawnImpactBurstParticles(origin + Vector3.up * 1.1f, dir, themeColor, bright, 110);

            switch (skill)
            {
                case PlayerHissatsuType.GodKnows: // 메시: 8.5m 대천사 황금 날개 + 18m 천상의 빛기둥 + 3중 천사 헤일로!
                    StartCoroutine(AnimateGoldenWingsVfx(playerTransform, themeColor, Mathf.Max(1.35f, duration)));
                    break;

                case PlayerHissatsuType.EmperorPenguin2: // 벨링엄: 10m 심연 소환진 + 7마리 거대 황제 펭귄 쇄도!
                    StartCoroutine(AnimateEmperorPenguinsVfx(origin + Vector3.up * 0.45f, dir, ball, themeColor));
                    break;

                case PlayerHissatsuType.TheWall: // 반 다이크: 10.5m×7.6m 7봉우리 화산 암벽 요새 + 마그마 균열!
                    StartCoroutine(AnimateDefenseBarrierVfx(origin + dir * 2.15f, dir, isSteelShield: false, themeColor, Mathf.Max(3.0f, duration)));
                    break;

                case PlayerHissatsuType.IronWall: // 베켄바우어: 11.5m×7.4m 회전 이지스 사이버 강철 요새 방패!
                    StartCoroutine(AnimateDefenseBarrierVfx(origin + dir * 2.15f, dir, isSteelShield: true, themeColor, Mathf.Max(3.0f, duration)));
                    break;

                case PlayerHissatsuType.IllusionBall: // 뎀벨레: 공 주변 공전하는 6개의 거대 네온 환영 축구공 + 광선 링!
                    StartCoroutine(AnimateIllusionBallsVfx(playerTransform, ball, themeColor, Mathf.Max(2.2f, duration)));
                    break;

                case PlayerHissatsuType.BunshinFeint: // 마라도나: 좌우 4명의 초대형 빛나는 잔상 분신 웨이브!
                    StartCoroutine(AnimatePhantomRunnersVfx(playerTransform, themeColor, Mathf.Max(2.2f, duration)));
                    break;

                case PlayerHissatsuType.HeavensTime: // 페드리: 15m 거대 황금 시계판 + 시간 정지 돔!
                    StartCoroutine(AnimateHeavensTimeClockVfx(origin, themeColor, bright, Mathf.Max(1.8f, duration)));
                    break;

                case PlayerHissatsuType.SnowAngel: // 말디니: 14m 절대영도 12개 거대 얼음 첨탑 성당 + 회전 눈결정!
                    StartCoroutine(AnimateSnowAngelDomainVfx(origin, themeColor, bright, Mathf.Max(2.3f, duration)));
                    break;

                case PlayerHissatsuType.WindGodsDance: // 비티냐: 10m 에메랄드 쌍회오리 태풍!
                    StartCoroutine(AnimateWindGodsCycloneVfx(playerTransform, themeColor, bright, Mathf.Max(1.8f, duration)));
                    break;

                case PlayerHissatsuType.ShippuuDash: // 누누 멘데스: 초대형 푸른 초음속 질풍 제트 스트림!
                    StartCoroutine(AnimateSpeedAuraFollowVfx(playerTransform, themeColor, bright, Mathf.Max(2.4f, duration)));
                    break;

                case PlayerHissatsuType.KillerSlide: // 하키미: 15m 낙뢰 5연타 + 쌍 플라즈마 드릴 어뢰!
                    StartCoroutine(AnimateKillerSlideThunderVfx(playerTransform, dir, themeColor, bright, Mathf.Max(1.45f, duration)));
                    break;

                case PlayerHissatsuType.IgniteSteal: // 카푸: 10m 화산 용암 기둥 6연 폭발 + 쌍화염 폭주 회오리!
                    StartCoroutine(AnimateIgniteStealInfernoVfx(playerTransform, themeColor, bright, Mathf.Max(3.0f, duration)));
                    break;

                case PlayerHissatsuType.FireTornado: // 호날두: 초대형 3D 화염 회오리 기둥
                {
                    bool prevReplay = IsReplayingVfx;
                    IsReplayingVfx = true; // 상위 HissatsuSkill 이벤트로 이미 기록됨 (중복 녹화 방지)
                    SpawnFireTornadoVortex(playerTransform, Mathf.Max(1.55f, duration));
                    IsReplayingVfx = prevReplay;
                    break;
                }

                case PlayerHissatsuType.BakunetsuStorm: // 호나우두 R9: 8.8m 초대형 화염 마신 강림 + 화산 대폭발!
                    StartCoroutine(AnimateBakunetsuMajinVfx(origin, dir, themeColor, Mathf.Max(1.45f, duration)));
                    break;

                case PlayerHissatsuType.EternalBlizzard: // 콜 파머: 10.5m 초대형 절대영도 빙하 토네이도 + 얼음 결정폭풍!
                    StartCoroutine(AnimateEternalBlizzardVortexVfx(playerTransform, dir, themeColor, bright, Mathf.Max(1.55f, duration)));
                    break;

                case PlayerHissatsuType.TigerDrive: // 마테우스: 6.5m 포효하는 황금 호랑이 헤드 + 초음속 마하콘!
                    StartCoroutine(AnimateTigerDriveRoarVfx(origin, dir, themeColor, bright, Mathf.Max(1.35f, duration)));
                    break;

                case PlayerHissatsuType.TenkuuOtoshi: // 펠레: 14m 우주 은하수 소용돌이 + 6개 행성 낙하 + 천공 성광 기둥!
                    StartCoroutine(AnimateTenkuuOtoshiGalaxyVfx(origin, dir, themeColor, bright, Mathf.Max(1.55f, duration)));
                    break;

                case PlayerHissatsuType.WolfLegend: // 음바페: 8m 거대 쌍발톱 네온 슬래시 + 초음속 늑대 충격파!
                    StartCoroutine(AnimateWolfLegendSlashVfx(playerTransform, dir, themeColor, bright, Mathf.Max(1.45f, duration)));
                    break;

                case PlayerHissatsuType.BananaShot: // 야말: 9.5m 황금 태양 초승달 블레이드 + 쌍 플라즈마 커브 리본!
                    StartCoroutine(AnimateBananaSolarArcVfx(origin, dir, themeColor, bright, Mathf.Max(1.25f, duration)));
                    break;

                case PlayerHissatsuType.LightningAccel: // 사비: 14m 6연발 낙뢰 번개 회랑 + 초광속 전류 폭주 오라!
                    StartCoroutine(AnimateLightningAccelVfx(playerTransform, dir, themeColor, bright, Mathf.Max(2.9f, duration)));
                    break;
            }
        }

        /// <summary>
        /// 필살기 슛 발사 직후 날아가는 축구공을 감싸는 초대형 혜성·소용돌이·충격파 3D 비행 오라!
        /// </summary>
        public void SpawnHissatsuBallFlightAura(SoccerBall ball, Vector3 launchDir, Color themeColor, float duration = 1.35f)
        {
            if (ball == null) return;
            RecordVfxEvent(new RecordedVfxEvent
            {
                kind = ReplayVfxKind.BallFlightAura,
                ball = ball,
                dir = launchDir,
                color = themeColor,
                duration = duration
            });
            StartCoroutine(AnimateBallFlightCometVfx(ball, launchDir, themeColor, duration));
        }

        /// <summary>
        /// 수비 필살기로 상대 공격을 차단·볼 강탈 성공 시:
        /// 상대 발끝에서 내 발로 볼을 끌어오는 강렬한 에너지 스틸 빔 + 볼 위치 대폭발 쇼크웨이브를 생성해
        /// '완벽하게 막고 뺏었다!'는 타격감을 즉각적으로 전달!
        /// </summary>
        public void SpawnBallStealImpactVfx(Vector3 fromOpponentPos, Vector3 toDefenderPos, Color themeColor)
        {
            RecordVfxEvent(new RecordedVfxEvent
            {
                kind = ReplayVfxKind.BallStealImpact,
                posA = fromOpponentPos,
                posB = toDefenderPos,
                color = themeColor,
                duration = 1.15f
            });
            StartCoroutine(AnimateBallStealImpactVfx(fromOpponentPos, toDefenderPos, themeColor));
        }

        private IEnumerator AnimateBallStealImpactVfx(Vector3 fromPos, Vector3 toPos, Color themeCol)
        {
            Color bright = Color.Lerp(themeCol, Color.white, 0.65f);
            Vector3 pA = fromPos + Vector3.up * 0.85f;
            Vector3 pB = toPos + Vector3.up * 0.55f;
            Vector3 delta = pB - pA;
            float dist = delta.magnitude;

            // 차단 지점 + 탈취 지점 양쪽 초대형 쇼크웨이브 + 95 스파크 폭발!
            StartCoroutine(SpawnShockwaveRing(pA, delta.sqrMagnitude > 0.01f ? delta.normalized : Vector3.up, themeCol, bright, 2.2f));
            StartCoroutine(SpawnShockwaveRing(pB, Vector3.up, bright, themeCol, 2.5f));
            SpawnImpactBurstParticles(pA, delta.sqrMagnitude > 0.01f ? delta.normalized : Vector3.up, themeCol, bright, 95);
            SpawnImpactBurstParticles(pB, Vector3.up, bright, themeCol, 75);

            if (dist < 0.25f) yield break;

            GameObject root = new GameObject("HissatsuBallStealTether3D");
            Material matBeam = MaterialHelper.CreateHdrUnlitMaterial(bright, 5.2f);
            Material matAura = MaterialHelper.CreateAdditiveVfxMaterial(themeCol, 4.6f, useRing: false);

            Transform beam = CreateGodHandPart(PrimitiveType.Cylinder, "StealBeam", root.transform,
                (pA + pB) * 0.5f, new Vector3(0.32f, dist * 0.5f, 0.32f),
                Quaternion.FromToRotation(Vector3.up, delta.normalized), matBeam).transform;
            Transform shell = CreateGodHandPart(PrimitiveType.Cylinder, "StealShell", root.transform,
                (pA + pB) * 0.5f, new Vector3(0.85f, dist * 0.5f, 0.85f),
                Quaternion.FromToRotation(Vector3.up, delta.normalized), matAura).transform;
            Transform orb = CreateGodHandPart(PrimitiveType.Sphere, "StealOrb", root.transform,
                pA, Vector3.one * 1.15f, Quaternion.identity, matBeam).transform;

            float dur = 0.46f;
            float elapsed = 0f;
            while (elapsed < dur)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / dur);
                float fade = 1f - t;
                beam.localScale = new Vector3(0.36f * fade, dist * 0.5f, 0.36f * fade);
                shell.localScale = new Vector3(0.95f * fade, dist * 0.5f, 0.95f * fade);
                orb.position = Vector3.Lerp(pA, pB, SmoothStep01(Mathf.Clamp01(t * 1.6f)));
                orb.localScale = Vector3.one * (1.25f * fade);
                yield return null;
            }

            Destroy(root);
            Destroy(matBeam);
            Destroy(matAura);
        }

        /// <summary>
        /// 필살기에 당한 상대 선수 몸에 직접 붙는 3D 피격 반응 이펙트:
        /// 거대 얼음 감옥(스노우 엔젤) / 고압 감전 번개 아크(킬러 슬라이드) / 벽 충돌 별빛 스턴 / 화염 폭발 / 시간정지 링!
        /// </summary>
        public void SpawnOpponentHitReactionVfx(Transform victim, HissatsuHitReactionType reaction, Color themeColor, float duration)
        {
            if (victim == null || reaction == HissatsuHitReactionType.None) return;
            RecordVfxEvent(new RecordedVfxEvent
            {
                kind = ReplayVfxKind.OpponentHitReaction,
                actorTransform = victim,
                posA = victim.position,
                reaction = reaction,
                color = themeColor,
                duration = Mathf.Max(0.75f, duration)
            });
            StartCoroutine(AnimateOpponentHitReactionVfx(victim, reaction, themeColor, Mathf.Max(0.75f, duration)));
        }

        private IEnumerator AnimateOpponentHitReactionVfx(Transform victim, HissatsuHitReactionType reaction, Color themeCol, float dur)
        {
            GameObject root = new GameObject("OpponentHitReaction_" + reaction);
            Color bright = Color.Lerp(themeCol, Color.white, 0.55f);

            if (reaction == HissatsuHitReactionType.IceFrozenStatue)
            {
                // 거대 반투명 2.35m 3D 얼음 결정 감옥에 상대 선수를 통째로 가둠 -> 해제 시 얼음 파편 산산조각!
                Material matIce = MaterialHelper.CreateAdditiveVfxMaterial(new Color(0.50f, 0.92f, 1.0f), 3.6f, useRing: false);
                Material matRim = MaterialHelper.CreateHdrUnlitMaterial(Color.white, 4.4f);
                Transform block = CreateGodHandPart(PrimitiveType.Cube, "IcePrisonBlock", root.transform,
                    new Vector3(0f, 1.15f, 0f), new Vector3(1.45f, 2.35f, 1.45f), Quaternion.Euler(0f, 22f, 0f), matIce).transform;
                CreateGodHandPart(PrimitiveType.Cube, "IceShardA", block, new Vector3(0.45f, 0.25f, 0.35f), new Vector3(0.45f, 1.1f, 0.45f), Quaternion.Euler(14f, 35f, -18f), matRim);
                CreateGodHandPart(PrimitiveType.Cube, "IceShardB", block, new Vector3(-0.45f, -0.15f, -0.35f), new Vector3(0.42f, 0.95f, 0.42f), Quaternion.Euler(-16f, -25f, 20f), matRim);

                float elapsed = 0f;
                while (elapsed < dur && victim != null)
                {
                    elapsed += Time.deltaTime;
                    float t = Mathf.Clamp01(elapsed / dur);
                    float pop = SmoothStep01(Mathf.Clamp01(t / 0.08f));
                    float shiver = t > 0.78f ? Mathf.Sin(elapsed * 55f) * 0.06f : 0f;
                    root.transform.position = victim.position + new Vector3(shiver, 0f, 0f);
                    root.transform.localScale = Vector3.one * Mathf.Max(0.01f, pop);
                    yield return null;
                }
                if (victim != null)
                    SpawnImpactBurstParticles(victim.position + Vector3.up * 1.1f, Vector3.up, new Color(0.6f, 0.95f, 1f), Color.white, 75);
                Destroy(root);
                Destroy(matIce);
                Destroy(matRim);
                yield break;
            }

            if (reaction == HissatsuHitReactionType.ElectroShock)
            {
                // 고압 전류 번개 아크가 몸 주변을 지글지글 감싸며 감전!
                Material matZap = MaterialHelper.CreateHdrUnlitMaterial(new Color(0.55f, 0.96f, 1.0f), 5.2f);
                Material matGold = MaterialHelper.CreateHdrUnlitMaterial(new Color(1.0f, 0.92f, 0.22f), 5.0f);
                Transform[] arcs = new Transform[6];
                for (int i = 0; i < 6; i++)
                {
                    arcs[i] = CreateGodHandPart(PrimitiveType.Cube, "ZapArc_" + i, root.transform,
                        Vector3.zero, new Vector3(0.14f, 1.65f, 0.14f), Quaternion.identity, i % 2 == 0 ? matZap : matGold).transform;
                }
                float elapsed = 0f;
                while (elapsed < dur && victim != null)
                {
                    elapsed += Time.deltaTime;
                    root.transform.position = victim.position;
                    for (int i = 0; i < arcs.Length; i++)
                    {
                        float a = elapsed * 24f + i * 1.05f;
                        arcs[i].localPosition = new Vector3(Mathf.Cos(a) * 0.68f, 0.95f + Mathf.Sin(a * 3f) * 0.35f, Mathf.Sin(a) * 0.68f);
                        arcs[i].localRotation = Quaternion.Euler(UnityEngine.Random.Range(-55f, 55f), a * 57f, UnityEngine.Random.Range(-55f, 55f));
                    }
                    yield return null;
                }
                Destroy(root);
                Destroy(matZap);
                Destroy(matGold);
                yield break;
            }

            if (reaction == HissatsuHitReactionType.TimeFreezePause)
            {
                // 황금빛 시간 봉인 링 2개가 상대를 감싸며 정지 표시!
                Material matRing = MaterialHelper.CreateAdditiveVfxMaterial(new Color(1.0f, 0.88f, 0.26f), 4.6f, useRing: true);
                Transform r1 = GameObject.CreatePrimitive(PrimitiveType.Quad).transform;
                Destroy(r1.GetComponent<Collider>());
                r1.SetParent(root.transform, false);
                r1.localPosition = new Vector3(0f, 1.05f, 0f);
                r1.localRotation = Quaternion.Euler(90f, 0f, 0f);
                r1.localScale = Vector3.one * 2.35f;
                r1.GetComponent<Renderer>().sharedMaterial = matRing;
                r1.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

                float elapsed = 0f;
                while (elapsed < dur && victim != null)
                {
                    elapsed += Time.deltaTime;
                    root.transform.position = victim.position;
                    r1.Rotate(0f, 0f, 120f * Time.deltaTime, Space.Self);
                    yield return null;
                }
                Destroy(root);
                Destroy(matRing);
                yield break;
            }

            // WallSlamKnockdown / FlameBlast / CycloneBlown: 충돌 폭발 스파크 + 머리 위 빙글빙글 스턴 별 4개!
            Material matStar = MaterialHelper.CreateHdrUnlitMaterial(
                reaction == HissatsuHitReactionType.FlameBlast ? new Color(1.0f, 0.42f, 0.08f) : new Color(1.0f, 0.90f, 0.24f), 4.8f);
            Material matBurst = MaterialHelper.CreateAdditiveVfxMaterial(themeCol, 4.4f, useRing: true);
            if (victim != null)
                SpawnImpactBurstParticles(victim.position + Vector3.up * 1.1f, Vector3.up, themeCol, bright, 65);

            Transform[] stars = new Transform[4];
            for (int i = 0; i < 4; i++)
            {
                stars[i] = CreateGodHandPart(PrimitiveType.Sphere, "StunStar_" + i, root.transform,
                    Vector3.zero, Vector3.one * 0.24f, Quaternion.identity, matStar).transform;
            }
            GameObject halo = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(halo.GetComponent<Collider>());
            halo.transform.SetParent(root.transform, false);
            halo.transform.localPosition = new Vector3(0f, 0.16f, 0f);
            halo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            halo.transform.localScale = Vector3.one * 2.6f;
            halo.GetComponent<Renderer>().sharedMaterial = matBurst;
            halo.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            float el = 0f;
            while (el < dur && victim != null)
            {
                el += Time.deltaTime;
                float t = Mathf.Clamp01(el / dur);
                root.transform.position = victim.position;
                float fade = t > 0.78f ? Mathf.Lerp(1f, 0f, (t - 0.78f) / 0.22f) : 1f;
                for (int i = 0; i < stars.Length; i++)
                {
                    float a = el * 9.5f + i * (Mathf.PI * 0.5f);
                    stars[i].localPosition = new Vector3(Mathf.Cos(a) * 0.78f, 1.25f + Mathf.Sin(a * 2f) * 0.12f, Mathf.Sin(a) * 0.78f);
                    stars[i].localScale = Vector3.one * (0.26f * fade);
                }
                halo.transform.localScale = Vector3.one * (2.6f * fade);
                halo.transform.Rotate(0f, 0f, 260f * Time.deltaTime, Space.Self);
                yield return null;
            }

            Destroy(root);
            Destroy(matStar);
            Destroy(matBurst);
        }

        /// <summary>
        /// 사비 에르난데스 전용 '루트 오브 스카이(Route Of Sky)' 초대형 천공 항로 패스 3D 이펙트:
        /// 출발지~도착지까지 하늘을 가로지르는 12개의 빛나는 천공 게이트 아치 +
        /// 도착 지점 16m 천상의 비콘 빛기둥 + 유성우 궤적!
        /// </summary>
        public void SpawnRouteOfSkyPassVfx(Vector3 startPos, Vector3 dropSpot, SoccerBall ball, Color themeColor, float flightTime)
        {
            StartCoroutine(AnimateRouteOfSkyHighwayVfx(startPos, dropSpot, ball, themeColor, Mathf.Max(1.0f, flightTime)));
        }

        private IEnumerator AnimateRouteOfSkyHighwayVfx(Vector3 startPos, Vector3 dropSpot, SoccerBall ball, Color themeCol, float flightTime)
        {
            GameObject root = new GameObject("ColossalRouteOfSkyHighway3D");
            Color cyan = new Color(0.28f, 0.88f, 1.0f, 1f);
            Color starWhite = new Color(0.92f, 0.98f, 1.0f, 1f);
            Color goldAccent = new Color(1.0f, 0.90f, 0.42f, 1f);

            Material matGate = MaterialHelper.CreateAdditiveVfxMaterial(cyan, 4.8f, useRing: true);
            Material matBeam = MaterialHelper.CreateAdditiveVfxMaterial(themeCol, 4.2f, useRing: false);
            Material matStar = MaterialHelper.CreateHdrUnlitMaterial(starWhite, 5.2f);
            Material matGold = MaterialHelper.CreateHdrUnlitMaterial(goldAccent, 4.8f);

            Vector3 flatDelta = new Vector3(dropSpot.x - startPos.x, 0f, dropSpot.z - startPos.z);
            float dist = Mathf.Max(4f, flatDelta.magnitude);
            Vector3 fwd = flatDelta.normalized;
            float peakHeight = Mathf.Clamp(dist * 0.24f, 4.2f, 9.5f);

            // 출발지 천공 발사 쇼크웨이브 + 대규모 성광 파티클!
            StartCoroutine(AnimateRadialZoneWaveVfx(startPos + Vector3.up * 0.20f, cyan, starWhite, 10.5f));
            SpawnImpactBurstParticles(startPos + Vector3.up * 1.1f, fwd, cyan, goldAccent, 180);

            // 1) 하늘을 가로지르는 12개의 초대형 천공 포털 아치 링 + 빛의 별길 노드!
            const int gateCount = 12;
            Transform[] gates = new Transform[gateCount];
            for (int i = 0; i < gateCount; i++)
            {
                float u = (i + 0.5f) / gateCount;
                Vector3 p = Vector3.Lerp(startPos, dropSpot, u);
                p.y = 0.65f + Mathf.Sin(u * Mathf.PI) * peakHeight;

                Vector3 pNext = Vector3.Lerp(startPos, dropSpot, Mathf.Min(1f, u + 0.05f));
                pNext.y = 0.65f + Mathf.Sin(Mathf.Min(1f, u + 0.05f) * Mathf.PI) * peakHeight;
                Vector3 tangent = (pNext - p).sqrMagnitude > 0.001f ? (pNext - p).normalized : fwd;

                Transform g = new GameObject("SkyGate_" + i).transform;
                g.SetParent(root.transform, false);
                g.position = p;
                g.rotation = Quaternion.LookRotation(tangent, Vector3.up);

                GameObject rq = GameObject.CreatePrimitive(PrimitiveType.Quad);
                Destroy(rq.GetComponent<Collider>());
                rq.transform.SetParent(g, false);
                rq.transform.localScale = Vector3.one * (3.2f + Mathf.Sin(u * Mathf.PI) * 2.2f);
                Renderer rr = rq.GetComponent<Renderer>();
                rr.sharedMaterial = matGate;
                rr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

                // 각 게이트 양옆 빛나는 황금 별 날개
                CreateGodHandPart(PrimitiveType.Cube, "WingL", g, new Vector3(-1.85f, 0f, 0f), new Vector3(1.1f, 0.16f, 0.22f), Quaternion.Euler(0f, 0f, 22f), i % 2 == 0 ? matGold : matStar);
                CreateGodHandPart(PrimitiveType.Cube, "WingR", g, new Vector3(1.85f, 0f, 0f), new Vector3(1.1f, 0.16f, 0.22f), Quaternion.Euler(0f, 0f, -22f), i % 2 == 0 ? matGold : matStar);
                gates[i] = g;
                g.localScale = Vector3.zero;
            }

            // 2) 도착 지점(리시버 위치) 16m 천상의 비콘 기둥 + 회전 타겟 마법진!
            Transform beaconRoot = new GameObject("SkyDestinationBeacon").transform;
            beaconRoot.SetParent(root.transform, false);
            beaconRoot.position = new Vector3(dropSpot.x, 0f, dropSpot.z);
            CreateGodHandPart(PrimitiveType.Cylinder, "BeaconPillar", beaconRoot,
                new Vector3(0f, 8.0f, 0f), new Vector3(2.4f, 8.2f, 2.4f), Quaternion.identity, matBeam);
            CreateGodHandPart(PrimitiveType.Cylinder, "BeaconCore", beaconRoot,
                new Vector3(0f, 8.0f, 0f), new Vector3(0.75f, 8.5f, 0.75f), Quaternion.identity, matStar);
            GameObject targetRune = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(targetRune.GetComponent<Collider>());
            targetRune.transform.SetParent(beaconRoot, false);
            targetRune.transform.localPosition = new Vector3(0f, 0.18f, 0f);
            targetRune.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            targetRune.transform.localScale = Vector3.one * 7.2f;
            targetRune.GetComponent<Renderer>().sharedMaterial = matGate;
            targetRune.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // 공을 감싸는 유성우 혜성 오라 동시 전개!
            if (ball != null)
                SpawnHissatsuBallFlightAura(ball, fwd, cyan, flightTime + 0.45f);

            float totalDur = flightTime + 0.65f;
            float elapsed = 0f;
            bool landedBurstDone = false;
            while (elapsed < totalDur)
            {
                float udt = Time.unscaledDeltaTime;
                elapsed += udt;
                float t = Mathf.Clamp01(elapsed / totalDur);
                float passProgress = Mathf.Clamp01(elapsed / flightTime);

                for (int i = 0; i < gateCount; i++)
                {
                    float u = (i + 0.5f) / gateCount;
                    float openT = Mathf.Clamp01((passProgress * 1.45f - u * 0.65f) / 0.25f);
                    float fade = t > 0.72f ? Mathf.Lerp(1f, 0f, (t - 0.72f) / 0.28f) : 1f;
                    float s = SmoothStep01(openT) * fade;
                    gates[i].localScale = Vector3.one * Mathf.Max(0.001f, s);
                    gates[i].Rotate(0f, 0f, (i % 2 == 0 ? 140f : -140f) * udt, Space.Self);
                }

                float beaconFade = t > 0.75f ? Mathf.Lerp(1f, 0f, (t - 0.75f) / 0.25f) : 1f;
                beaconRoot.localScale = new Vector3(beaconFade, 1f, beaconFade);
                targetRune.transform.Rotate(0f, 0f, 220f * udt, Space.Self);

                if (!landedBurstDone && passProgress >= 0.92f)
                {
                    landedBurstDone = true;
                    StartCoroutine(AnimateRadialZoneWaveVfx(new Vector3(dropSpot.x, 0.22f, dropSpot.z), goldAccent, cyan, 8.5f));
                    SpawnImpactBurstParticles(dropSpot + Vector3.up * 0.6f, Vector3.up, cyan, goldAccent, 120);
                }
                yield return null;
            }

            Destroy(root);
            Destroy(matGate);
            Destroy(matBeam);
            Destroy(matStar);
            Destroy(matGold);
        }

        private IEnumerator AnimateBallFlightCometVfx(SoccerBall ball, Vector3 launchDir, Color themeCol, float dur)
        {
            GameObject root = new GameObject("HissatsuBallComet3D");
            Color bright = Color.Lerp(themeCol, Color.white, 0.55f);
            Material matCore = MaterialHelper.CreateAdditiveVfxMaterial(bright, 5.2f, useRing: false);
            Material matAura = MaterialHelper.CreateAdditiveVfxMaterial(themeCol, 4.4f, useRing: true);

            Transform coreSphere = CreateGodHandPart(PrimitiveType.Sphere, "CometCore", root.transform,
                Vector3.zero, Vector3.one * 1.15f, Quaternion.identity, matCore).transform;
            Transform outerCone = CreateGodHandPart(PrimitiveType.Capsule, "CometTail", root.transform,
                new Vector3(0f, 0f, -1.65f), new Vector3(1.45f, 2.25f, 1.45f), Quaternion.Euler(90f, 0f, 0f), matCore).transform;

            Transform[] rings = new Transform[3];
            for (int i = 0; i < 3; i++)
            {
                GameObject rq = GameObject.CreatePrimitive(PrimitiveType.Quad);
                Destroy(rq.GetComponent<Collider>());
                rq.transform.SetParent(root.transform, false);
                rq.transform.localPosition = new Vector3(0f, 0f, -0.55f * i);
                rq.transform.localScale = Vector3.one * (2.3f + i * 0.75f);
                Renderer rr = rq.GetComponent<Renderer>();
                rr.sharedMaterial = matAura;
                rr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                rings[i] = rq.transform;
            }

            float elapsed = 0f;
            float ringPulseAccum = 0f;
            while (elapsed < dur && ball != null)
            {
                float udt = Time.deltaTime;
                elapsed += udt;
                ringPulseAccum += udt;
                float t = Mathf.Clamp01(elapsed / dur);
                Vector3 vel = ball.Rb != null ? ball.Rb.linearVelocity : launchDir * 35f;
                Vector3 dir = vel.sqrMagnitude > 1f ? vel.normalized : (launchDir.sqrMagnitude > 0.01f ? launchDir.normalized : Vector3.right);

                root.transform.position = ball.transform.position;
                root.transform.rotation = Quaternion.LookRotation(dir, Vector3.up);

                float fade = t > 0.75f ? Mathf.Lerp(1f, 0f, (t - 0.75f) / 0.25f) : 1f;
                float pulse = 1f + Mathf.Sin(elapsed * 28f) * 0.14f;
                root.transform.localScale = Vector3.one * Mathf.Max(0.01f, fade * pulse);
                coreSphere.Rotate(0f, 0f, 540f * udt, Space.Self);
                outerCone.Rotate(0f, 380f * udt, 0f, Space.Self);
                for (int i = 0; i < rings.Length; i++)
                    rings[i].Rotate(0f, 0f, (i % 2 == 0 ? 480f : -480f) * udt, Space.Self);

                if (ringPulseAccum >= 0.09f && t < 0.80f)
                {
                    ringPulseAccum = 0f;
                    StartCoroutine(SpawnShockwaveRing(ball.transform.position, dir, themeCol, bright, 1.55f));
                }

                if (ball.CurrentOwner != null || ball.IsHeldByGoalkeeper)
                    break;
                yield return null;
            }

            Destroy(root);
            Destroy(matCore);
            Destroy(matAura);
        }

        private IEnumerator AnimateGoldenWingsVfx(Transform anchor, Color themeCol, float dur)
        {
            GameObject root = new GameObject("GodKnowsArchangel3D");
            Color bright = Color.Lerp(themeCol, Color.white, 0.55f);
            Material matGold = MaterialHelper.CreateHdrUnlitMaterial(themeCol, 3.8f);
            Material matWhite = MaterialHelper.CreateHdrUnlitMaterial(Color.white, 4.6f);
            Material matBeam = MaterialHelper.CreateAdditiveVfxMaterial(themeCol, 4.2f, useRing: false);
            Material matHalo = MaterialHelper.CreateAdditiveVfxMaterial(bright, 4.8f, useRing: true);

            // 18m 천상의 황금 빛기둥!
            Transform skyBeam = CreateGodHandPart(PrimitiveType.Cylinder, "HeavenlyBeam", root.transform,
                new Vector3(0f, 9.0f, 0f), new Vector3(3.6f, 9.5f, 3.6f), Quaternion.identity, matBeam).transform;
            Transform innerBeam = CreateGodHandPart(PrimitiveType.Cylinder, "HeavenlyCore", root.transform,
                new Vector3(0f, 9.0f, 0f), new Vector3(1.4f, 9.8f, 1.4f), Quaternion.identity, matWhite).transform;

            // 3중 회전 천사 헤일로 링
            Transform[] halos = new Transform[3];
            for (int h = 0; h < 3; h++)
            {
                GameObject hq = GameObject.CreatePrimitive(PrimitiveType.Quad);
                Destroy(hq.GetComponent<Collider>());
                hq.transform.SetParent(root.transform, false);
                hq.transform.localPosition = new Vector3(0f, 0.45f + h * 1.95f, 0f);
                hq.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                hq.transform.localScale = Vector3.one * (6.2f - h * 1.3f);
                Renderer hr = hq.GetComponent<Renderer>();
                hr.sharedMaterial = matHalo;
                hr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                halos[h] = hq.transform;
            }

            // 8.5m 날개폭 14깃털 다층 대천사 황금 날개!
            Transform wingL = new GameObject("ArchWingL").transform;
            Transform wingR = new GameObject("ArchWingR").transform;
            wingL.SetParent(root.transform, false);
            wingR.SetParent(root.transform, false);
            wingL.localPosition = new Vector3(-0.35f, 1.65f, -0.35f);
            wingR.localPosition = new Vector3(0.35f, 1.65f, -0.35f);

            for (int f = 0; f < 7; f++)
            {
                float len = 4.6f - f * 0.42f;
                float ang = 28f - f * 12f;
                float yOff = 1.45f - f * 0.34f;
                Material fm = f % 2 == 0 ? matGold : matWhite;
                CreateGodHandPart(PrimitiveType.Cube, "FL_" + f, wingL,
                    new Vector3(-len * 0.55f, yOff, -0.14f * f),
                    new Vector3(len, 0.42f, 0.12f), Quaternion.Euler(0f, 18f, ang), fm);
                CreateGodHandPart(PrimitiveType.Cube, "FR_" + f, wingR,
                    new Vector3(len * 0.55f, yOff, -0.14f * f),
                    new Vector3(len, 0.42f, 0.12f), Quaternion.Euler(0f, -18f, -ang), fm);
            }

            float elapsed = 0f;
            while (elapsed < dur)
            {
                elapsed += Time.unscaledDeltaTime;
                if (anchor != null)
                {
                    root.transform.position = anchor.position;
                    root.transform.rotation = anchor.rotation;
                }
                float t = Mathf.Clamp01(elapsed / dur);
                float flap = Mathf.Sin(elapsed * 10f) * 20f;
                wingL.localRotation = Quaternion.Euler(0f, 16f + flap, 0f);
                wingR.localRotation = Quaternion.Euler(0f, -16f - flap, 0f);
                for (int h = 0; h < halos.Length; h++)
                    halos[h].Rotate(0f, 0f, (h % 2 == 0 ? 180f : -220f) * Time.unscaledDeltaTime, Space.Self);
                float scale = t < 0.18f ? SmoothStep01(t / 0.18f) : (t > 0.78f ? Mathf.Lerp(1f, 0f, (t - 0.78f) / 0.22f) : 1f);
                root.transform.localScale = Vector3.one * Mathf.Max(0.01f, scale);
                float beamPulse = 1f + Mathf.Sin(elapsed * 22f) * 0.12f;
                skyBeam.localScale = new Vector3(3.6f * beamPulse, 9.5f, 3.6f * beamPulse);
                innerBeam.localScale = new Vector3(1.4f * beamPulse, 9.8f, 1.4f * beamPulse);
                yield return null;
            }

            Destroy(root);
            Destroy(matGold);
            Destroy(matWhite);
            Destroy(matBeam);
            Destroy(matHalo);
        }

        private IEnumerator AnimateEmperorPenguinsVfx(Vector3 startPos, Vector3 dir, SoccerBall ball, Color themeCol)
        {
            GameObject root = new GameObject("EmperorPenguinsColossal3D");
            Color crimson = new Color(1.0f, 0.16f, 0.42f, 1f);
            Color bright = Color.Lerp(themeCol, Color.white, 0.45f);
            Material matBody = MaterialHelper.CreateHdrUnlitMaterial(themeCol, 3.6f);
            Material matBelly = MaterialHelper.CreateHdrUnlitMaterial(new Color(0.95f, 0.88f, 1.0f), 4.2f);
            Material matEye = MaterialHelper.CreateHdrUnlitMaterial(crimson, 5.0f);
            Material matRune = MaterialHelper.CreateAdditiveVfxMaterial(themeCol, 4.8f, useRing: true);

            // 10m 심연 소환 마법진
            GameObject circle = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(circle.GetComponent<Collider>());
            circle.transform.SetParent(root.transform, false);
            circle.transform.position = new Vector3(startPos.x, 0.14f, startPos.z);
            circle.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            circle.transform.localScale = Vector3.one * 10.5f;
            Renderer cr = circle.GetComponent<Renderer>();
            cr.sharedMaterial = matRune;
            cr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // 7마리 거대 황제 펭귄(2.4배 스케일 + 날개 + 붉은 안광!)
            Transform[] penguins = new Transform[7];
            for (int i = 0; i < 7; i++)
            {
                Transform pg = new GameObject("EmperorPenguin_" + i).transform;
                pg.SetParent(root.transform, false);
                CreateGodHandPart(PrimitiveType.Capsule, "Body", pg, Vector3.zero, new Vector3(0.75f, 0.95f, 0.75f), Quaternion.Euler(78f, 0f, 0f), matBody);
                CreateGodHandPart(PrimitiveType.Sphere, "Belly", pg, new Vector3(0f, -0.10f, 0.35f), new Vector3(0.55f, 0.55f, 0.55f), Quaternion.identity, matBelly);
                CreateGodHandPart(PrimitiveType.Cube, "WingL", pg, new Vector3(-0.52f, 0f, 0f), new Vector3(0.45f, 0.12f, 0.65f), Quaternion.Euler(0f, 0f, 24f), matBody);
                CreateGodHandPart(PrimitiveType.Cube, "WingR", pg, new Vector3(0.52f, 0f, 0f), new Vector3(0.45f, 0.12f, 0.65f), Quaternion.Euler(0f, 0f, -24f), matBody);
                CreateGodHandPart(PrimitiveType.Sphere, "Beak", pg, new Vector3(0f, 0.08f, 0.82f), new Vector3(0.24f, 0.20f, 0.42f), Quaternion.identity, matEye);
                penguins[i] = pg;
            }

            StartCoroutine(AnimateRadialZoneWaveVfx(new Vector3(startPos.x, 0.2f, startPos.z), themeCol, crimson, 10.0f));

            float dur = 1.45f;
            float elapsed = 0f;
            while (elapsed < dur)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / dur);
                circle.transform.Rotate(0f, 0f, 240f * Time.unscaledDeltaTime, Space.Self);
                circle.transform.localScale = Vector3.one * (10.5f * (1f - Mathf.Max(0f, t - 0.55f) / 0.45f));

                Vector3 center = (ball != null && ball.CurrentOwner == null)
                    ? ball.transform.position
                    : (startPos + dir * (t * 28f));
                Vector3 right = Vector3.Cross(Vector3.up, dir).normalized;
                for (int i = 0; i < penguins.Length; i++)
                {
                    float ang = elapsed * 14f + i * (Mathf.PI * 2f / penguins.Length);
                    float radius = Mathf.Lerp(2.8f, 0.85f, t);
                    Vector3 offset = (right * Mathf.Cos(ang) + Vector3.up * Mathf.Sin(ang)) * radius - dir * (0.35f + i * 0.38f);
                    penguins[i].position = center + offset;
                    penguins[i].rotation = Quaternion.LookRotation(dir, Vector3.up);
                    penguins[i].localScale = Vector3.one * Mathf.Lerp(1.15f, 0.65f, t);
                }
                yield return null;
            }

            Destroy(root);
            Destroy(matBody);
            Destroy(matBelly);
            Destroy(matEye);
            Destroy(matRune);
        }

        private IEnumerator AnimateDefenseBarrierVfx(Vector3 wallPos, Vector3 faceDir, bool isSteelShield, Color themeCol, float dur)
        {
            GameObject root = new GameObject(isSteelShield ? "ColossalIronWall3D" : "ColossalTheWall3D");
            root.transform.position = new Vector3(wallPos.x, 0f, wallPos.z);
            root.transform.rotation = Quaternion.LookRotation(faceDir, Vector3.up);

            Color bright = Color.Lerp(themeCol, Color.white, 0.55f);
            Material matMain = isSteelShield
                ? MaterialHelper.CreateLitMaterial(new Color(0.76f, 0.86f, 0.98f), smoothness: 0.86f, metallic: 0.92f, emissionHdr: themeCol * 0.95f)
                : MaterialHelper.CreateLitMaterial(new Color(0.42f, 0.30f, 0.19f), smoothness: 0.16f, metallic: 0.08f, emissionHdr: new Color(0.95f, 0.45f, 0.12f) * 0.42f);
            Material matTrim = MaterialHelper.CreateHdrUnlitMaterial(themeCol, 4.2f);
            Material matBright = MaterialHelper.CreateHdrUnlitMaterial(bright, 5.0f);
            Material matHalo = MaterialHelper.CreateAdditiveVfxMaterial(themeCol, 4.8f, useRing: true);

            // 대지 균열·공명 파동 + 대규모 암석/스파크 폭발!
            StartCoroutine(AnimateRadialZoneWaveVfx(new Vector3(wallPos.x, 0.18f, wallPos.z), themeCol, bright, 11.5f));
            SpawnImpactBurstParticles(new Vector3(wallPos.x, 1.5f, wallPos.z), Vector3.up, themeCol, bright, 180);

            Transform pivot = new GameObject("ColossalBarrierPivot").transform;
            pivot.SetParent(root.transform, false);

            Transform[] spinRings = new Transform[3];
            Transform[] debris = new Transform[6];

            if (isSteelShield)
            {
                // 베켄바우어 '아이언 월': 11.5m × 7.4m 초대형 사이버 강철 이지스 요새 + 쌍에너지 날개 + 3중 회전 홀로 링!
                CreateGodHandPart(PrimitiveType.Cube, "AegisCore", pivot, new Vector3(0f, 3.65f, 0f), new Vector3(6.8f, 7.2f, 0.72f), Quaternion.identity, matMain);
                CreateGodHandPart(PrimitiveType.Cube, "AegisWingL", pivot, new Vector3(-4.45f, 3.15f, -0.45f), new Vector3(3.4f, 5.8f, 0.62f), Quaternion.Euler(0f, 22f, 6f), matMain);
                CreateGodHandPart(PrimitiveType.Cube, "AegisWingR", pivot, new Vector3(4.45f, 3.15f, -0.45f), new Vector3(3.4f, 5.8f, 0.62f), Quaternion.Euler(0f, -22f, -6f), matMain);
                CreateGodHandPart(PrimitiveType.Cube, "AegisCrownTop", pivot, new Vector3(0f, 7.35f, 0.12f), new Vector3(7.6f, 0.42f, 0.92f), Quaternion.identity, matBright);
                CreateGodHandPart(PrimitiveType.Cube, "AegisBaseTrim", pivot, new Vector3(0f, 0.25f, 0.12f), new Vector3(11.6f, 0.45f, 1.15f), Quaternion.identity, matTrim);

                // 5개의 수직 레이저 강철 그리드 기둥
                for (int b = -2; b <= 2; b++)
                {
                    CreateGodHandPart(PrimitiveType.Cylinder, "LaserBar_" + b, pivot,
                        new Vector3(b * 2.15f, 3.8f, 0.42f), new Vector3(0.24f, 3.9f, 0.24f), Quaternion.identity, b == 0 ? matBright : matTrim);
                }

                // 전면 3중 회전 에너지 링
                for (int r = 0; r < 3; r++)
                {
                    GameObject rq = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    Destroy(rq.GetComponent<Collider>());
                    rq.transform.SetParent(pivot, false);
                    rq.transform.localPosition = new Vector3(0f, 3.65f, 0.65f + r * 0.22f);
                    rq.transform.localScale = Vector3.one * (5.2f + r * 2.2f);
                    Renderer rr = rq.GetComponent<Renderer>();
                    rr.sharedMaterial = matHalo;
                    rr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    spinRings[r] = rq.transform;
                }
            }
            else
            {
                // 반 다이크 '더 월': 10.5m × 7.6m 7개 거대 화산 암벽 산맥 + 마그마 균열 + 공중 부유 암석 6개!
                CreateGodHandPart(PrimitiveType.Cube, "PeakCenter", pivot, new Vector3(0f, 3.85f, 0f), new Vector3(3.6f, 7.6f, 2.2f), Quaternion.Euler(0f, 4f, 0f), matMain);
                CreateGodHandPart(PrimitiveType.Cube, "PeakMidL", pivot, new Vector3(-2.65f, 3.15f, -0.25f), new Vector3(2.8f, 6.2f, 1.95f), Quaternion.Euler(0f, 12f, 7f), matMain);
                CreateGodHandPart(PrimitiveType.Cube, "PeakMidR", pivot, new Vector3(2.65f, 3.15f, -0.25f), new Vector3(2.8f, 6.2f, 1.95f), Quaternion.Euler(0f, -12f, -7f), matMain);
                CreateGodHandPart(PrimitiveType.Cube, "PeakOutL", pivot, new Vector3(-4.85f, 2.25f, -0.60f), new Vector3(2.3f, 4.5f, 1.65f), Quaternion.Euler(0f, 20f, 14f), matMain);
                CreateGodHandPart(PrimitiveType.Cube, "PeakOutR", pivot, new Vector3(4.85f, 2.25f, -0.60f), new Vector3(2.3f, 4.5f, 1.65f), Quaternion.Euler(0f, -20f, -14f), matMain);
                CreateGodHandPart(PrimitiveType.Cube, "MagmaVeinC", pivot, new Vector3(0f, 3.4f, 1.08f), new Vector3(0.45f, 6.4f, 0.25f), Quaternion.Euler(0f, 0f, 6f), matBright);
                CreateGodHandPart(PrimitiveType.Cube, "MagmaVeinL", pivot, new Vector3(-2.6f, 2.6f, 0.78f), new Vector3(0.36f, 4.8f, 0.22f), Quaternion.Euler(0f, 0f, -10f), matTrim);
                CreateGodHandPart(PrimitiveType.Cube, "MagmaVeinR", pivot, new Vector3(2.6f, 2.6f, 0.78f), new Vector3(0.36f, 4.8f, 0.22f), Quaternion.Euler(0f, 0f, 10f), matTrim);
                CreateGodHandPart(PrimitiveType.Cube, "MagmaBase", pivot, new Vector3(0f, 0.16f, 0f), new Vector3(11.2f, 0.34f, 2.8f), Quaternion.identity, matTrim);

                for (int d = 0; d < 6; d++)
                {
                    float xPos = -4.2f + d * 1.68f;
                    debris[d] = CreateGodHandPart(PrimitiveType.Cube, "Boulder_" + d, pivot,
                        new Vector3(xPos, 5.2f + (d % 3) * 1.1f, 0.9f), Vector3.one * (0.72f + (d % 2) * 0.35f),
                        Quaternion.Euler(d * 31f, d * 47f, d * 19f), d % 2 == 0 ? matMain : matTrim).transform;
                }
            }

            float elapsed = 0f;
            while (elapsed < dur)
            {
                float udt = Time.unscaledDeltaTime;
                elapsed += udt;
                float t = Mathf.Clamp01(elapsed / dur);
                float rise = t < 0.12f ? SmoothStep01(t / 0.12f) : (t > 0.84f ? Mathf.Lerp(1f, 0f, (t - 0.84f) / 0.16f) : 1f);
                float tremor = t < 0.22f ? Mathf.Sin(elapsed * 55f) * 0.12f * (1f - t / 0.22f) : 0f;
                pivot.localPosition = new Vector3(tremor, (rise - 1f) * 7.8f, 0f);

                for (int r = 0; r < spinRings.Length; r++)
                {
                    if (spinRings[r] != null)
                        spinRings[r].Rotate(0f, 0f, (r % 2 == 0 ? 160f : -210f) * udt, Space.Self);
                }
                for (int d = 0; d < debris.Length; d++)
                {
                    if (debris[d] != null)
                    {
                        debris[d].Rotate(120f * udt, 180f * udt, 90f * udt, Space.Self);
                        Vector3 lp = debris[d].localPosition;
                        lp.y += Mathf.Sin(elapsed * 5f + d) * 0.015f;
                        debris[d].localPosition = lp;
                    }
                }
                yield return null;
            }

            Destroy(root);
            Destroy(matMain);
            Destroy(matTrim);
            Destroy(matBright);
            Destroy(matHalo);
        }

        private IEnumerator AnimateSnowAngelDomainVfx(Vector3 center, Color themeCol, Color brightCol, float dur)
        {
            GameObject root = new GameObject("ColossalSnowAngelDomain3D");
            root.transform.position = new Vector3(center.x, 0f, center.z);

            Material matIce = MaterialHelper.CreateLitMaterial(new Color(0.68f, 0.94f, 1.0f), smoothness: 0.94f, metallic: 0.25f, emissionHdr: themeCol * 1.45f);
            Material matCore = MaterialHelper.CreateHdrUnlitMaterial(brightCol, 4.4f);
            Material matHalo = MaterialHelper.CreateAdditiveVfxMaterial(themeCol, 4.8f, useRing: true);

            // 18m 절대영도 빙결 파동 2중 전개 + 대규모 눈보라 파티클!
            StartCoroutine(AnimateRadialZoneWaveVfx(center + Vector3.up * 0.20f, themeCol, brightCol, 12.5f));
            SpawnImpactBurstParticles(center + Vector3.up * 1.4f, Vector3.up, themeCol, Color.white, 210);

            // 12개의 거대 5.5m 빙하 첨탑이 육각 성당 형태로 솟아오름!
            Transform spiresRoot = new GameObject("IceSpires").transform;
            spiresRoot.SetParent(root.transform, false);
            for (int i = 0; i < 12; i++)
            {
                float ang = i * (Mathf.PI * 2f / 12f);
                float rad = i % 2 == 0 ? 5.6f : 7.8f;
                float h = i % 2 == 0 ? 5.8f : 4.2f;
                CreateGodHandPart(PrimitiveType.Cube, "IceSpire_" + i, spiresRoot,
                    new Vector3(Mathf.Cos(ang) * rad, h * 0.45f, Mathf.Sin(ang) * rad),
                    new Vector3(0.85f, h, 0.85f),
                    Quaternion.Euler(Mathf.Sin(ang) * 16f, -ang * Mathf.Rad2Deg, -Mathf.Cos(ang) * 16f),
                    i % 2 == 0 ? matIce : matCore);
            }

            // 공중에 떠서 회전하는 9m 거대 6각 얼음 별!
            Transform starRoot = new GameObject("GiantSnowStar").transform;
            starRoot.SetParent(root.transform, false);
            starRoot.localPosition = new Vector3(0f, 3.6f, 0f);
            for (int s = 0; s < 3; s++)
            {
                CreateGodHandPart(PrimitiveType.Cube, "StarArm_" + s, starRoot,
                    Vector3.zero, new Vector3(9.6f, 0.26f, 0.55f), Quaternion.Euler(0f, s * 60f, 0f), matCore);
            }

            GameObject frostFloor = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(frostFloor.GetComponent<Collider>());
            frostFloor.transform.SetParent(root.transform, false);
            frostFloor.transform.localPosition = new Vector3(0f, 0.15f, 0f);
            frostFloor.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            frostFloor.transform.localScale = Vector3.one * 17.5f;
            Renderer fr = frostFloor.GetComponent<Renderer>();
            fr.sharedMaterial = matHalo;
            fr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            float elapsed = 0f;
            while (elapsed < dur)
            {
                float udt = Time.unscaledDeltaTime;
                elapsed += udt;
                float t = Mathf.Clamp01(elapsed / dur);
                float rise = t < 0.16f ? SmoothStep01(t / 0.16f) : (t > 0.80f ? Mathf.Lerp(1f, 0f, (t - 0.80f) / 0.20f) : 1f);
                spiresRoot.localPosition = new Vector3(0f, (rise - 1f) * 5.6f, 0f);
                starRoot.Rotate(0f, 150f * udt, 0f, Space.Self);
                starRoot.localScale = Vector3.one * Mathf.Max(0.01f, rise);
                frostFloor.transform.Rotate(0f, 0f, -90f * udt, Space.Self);
                frostFloor.transform.localScale = Vector3.one * (17.5f * Mathf.Max(0.01f, rise));
                yield return null;
            }

            Destroy(root);
            Destroy(matIce);
            Destroy(matCore);
            Destroy(matHalo);
        }

        private IEnumerator AnimateIgniteStealInfernoVfx(Transform player, Color themeCol, Color brightCol, float dur)
        {
            GameObject pillarRoot = new GameObject("ColossalIgnitePillars3D");
            Vector3 origin = player != null ? player.position : Vector3.zero;
            pillarRoot.transform.position = new Vector3(origin.x, 0f, origin.z);

            Material matFlame = MaterialHelper.CreateAdditiveVfxMaterial(themeCol, 4.6f, useRing: false);
            Material matCore = MaterialHelper.CreateHdrUnlitMaterial(new Color(1.0f, 0.92f, 0.35f), 5.0f);
            Material matRing = MaterialHelper.CreateAdditiveVfxMaterial(themeCol, 4.8f, useRing: true);

            StartCoroutine(AnimateRadialZoneWaveVfx(origin + Vector3.up * 0.20f, themeCol, brightCol, 11.5f));
            SpawnImpactBurstParticles(origin + Vector3.up * 1.4f, Vector3.up, themeCol, new Color(1f, 0.9f, 0.3f), 220);

            // 6개의 7.8m 초대형 화산 용암 화염 기둥 폭발!
            Transform[] pillars = new Transform[6];
            for (int i = 0; i < 6; i++)
            {
                float ang = i * (Mathf.PI * 2f / 6f);
                Vector3 pos = new Vector3(Mathf.Cos(ang) * 4.8f, 3.8f, Mathf.Sin(ang) * 4.8f);
                pillars[i] = CreateGodHandPart(PrimitiveType.Cylinder, "LavaPillar_" + i, pillarRoot.transform,
                    pos, new Vector3(1.45f, 3.9f, 1.45f), Quaternion.identity, i % 2 == 0 ? matFlame : matCore).transform;
            }

            // 카푸 몸을 감싸고 따라다니는 쌍화염 폭주 오라!
            GameObject followRoot = new GameObject("IgniteRunnerAura3D");
            Transform[] ribs = new Transform[4];
            for (int r = 0; r < 4; r++)
            {
                ribs[r] = CreateGodHandPart(PrimitiveType.Cube, "FlameRib_" + r, followRoot.transform,
                    Vector3.zero, new Vector3(0.42f, 2.8f, 0.42f), Quaternion.Euler(22f, r * 90f, 16f), r % 2 == 0 ? matFlame : matCore).transform;
            }
            GameObject auraRing = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(auraRing.GetComponent<Collider>());
            auraRing.transform.SetParent(followRoot.transform, false);
            auraRing.transform.localPosition = new Vector3(0f, 0.18f, 0f);
            auraRing.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            auraRing.transform.localScale = Vector3.one * 4.2f;
            Renderer ar = auraRing.GetComponent<Renderer>();
            ar.sharedMaterial = matRing;
            ar.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            float elapsed = 0f;
            while (elapsed < dur)
            {
                float udt = Time.unscaledDeltaTime;
                elapsed += udt;
                float t = Mathf.Clamp01(elapsed / dur);
                float pScale = t < 0.42f ? Mathf.Sin((t / 0.42f) * Mathf.PI) : 0f;
                pillarRoot.transform.localScale = new Vector3(1f, Mathf.Max(0.01f, pScale), 1f);
                pillarRoot.transform.Rotate(0f, 140f * udt, 0f, Space.Self);

                if (player != null)
                {
                    followRoot.transform.position = player.position;
                    for (int r = 0; r < ribs.Length; r++)
                    {
                        float ang = elapsed * 14f + r * (Mathf.PI * 0.5f);
                        ribs[r].localPosition = new Vector3(Mathf.Cos(ang) * 1.15f, 1.35f + Mathf.Sin(ang * 2f) * 0.35f, Mathf.Sin(ang) * 1.15f);
                        ribs[r].Rotate(0f, 360f * udt, 0f, Space.Self);
                    }
                    auraRing.transform.Rotate(0f, 0f, 420f * udt, Space.Self);
                    float fade = t > 0.82f ? Mathf.Lerp(1f, 0f, (t - 0.82f) / 0.18f) : 1f;
                    followRoot.transform.localScale = Vector3.one * Mathf.Max(0.01f, fade);
                }
                yield return null;
            }

            Destroy(pillarRoot);
            Destroy(followRoot);
            Destroy(matFlame);
            Destroy(matCore);
            Destroy(matRing);
        }

        private IEnumerator AnimateKillerSlideThunderVfx(Transform player, Vector3 dir, Color themeCol, Color brightCol, float dur)
        {
            GameObject root = new GameObject("ColossalKillerSlideThunder3D");
            Material matBolt = MaterialHelper.CreateHdrUnlitMaterial(brightCol, 5.2f);
            Material matDrill = MaterialHelper.CreateAdditiveVfxMaterial(themeCol, 4.6f, useRing: false);
            Material matRing = MaterialHelper.CreateAdditiveVfxMaterial(brightCol, 4.8f, useRing: true);

            // 5연발 15m 하늘-지면 지그재그 낙뢰 기둥!
            Vector3 basePos = player != null ? player.position : Vector3.zero;
            Transform boltsRoot = new GameObject("SkyBolts").transform;
            boltsRoot.SetParent(root.transform, false);
            boltsRoot.position = basePos;
            for (int b = 0; b < 5; b++)
            {
                Vector3 bOff = dir * (b * 2.4f) + new Vector3(UnityEngine.Random.Range(-1.4f, 1.4f), 0f, UnityEngine.Random.Range(-1.4f, 1.4f));
                for (int seg = 0; seg < 4; seg++)
                {
                    CreateGodHandPart(PrimitiveType.Cube, "Bolt_" + b + "_" + seg, boltsRoot,
                        bOff + new Vector3(UnityEngine.Random.Range(-0.55f, 0.55f), 1.8f + seg * 3.4f, UnityEngine.Random.Range(-0.55f, 0.55f)),
                        new Vector3(0.32f, 3.8f, 0.32f),
                        Quaternion.Euler(UnityEngine.Random.Range(-18f, 18f), 0f, UnityEngine.Random.Range(-18f, 18f)),
                        matBolt);
                }
            }
            SpawnImpactBurstParticles(basePos + Vector3.up * 1.2f, dir, themeCol, Color.white, 200);

            // 하키미 전신을 감싸는 초대형 쌍 번개 드릴 어뢰 콘!
            Transform drillRoot = new GameObject("LightningTorpedoDrill").transform;
            drillRoot.SetParent(root.transform, false);
            CreateGodHandPart(PrimitiveType.Capsule, "DrillOuter", drillRoot,
                new Vector3(0f, 0.65f, 0.4f), new Vector3(2.2f, 2.8f, 2.2f), Quaternion.Euler(90f, 0f, 0f), matDrill);
            CreateGodHandPart(PrimitiveType.Cube, "DrillBlade1", drillRoot,
                new Vector3(0f, 0.65f, 0.5f), new Vector3(3.2f, 0.24f, 3.8f), Quaternion.Euler(0f, 0f, 35f), matBolt);
            CreateGodHandPart(PrimitiveType.Cube, "DrillBlade2", drillRoot,
                new Vector3(0f, 0.65f, 0.5f), new Vector3(3.2f, 0.24f, 3.8f), Quaternion.Euler(0f, 0f, -35f), matBolt);

            float elapsed = 0f;
            float ringTimer = 0f;
            while (elapsed < dur)
            {
                float udt = Time.unscaledDeltaTime;
                elapsed += udt;
                ringTimer += udt;
                float t = Mathf.Clamp01(elapsed / dur);
                boltsRoot.gameObject.SetActive(t < 0.35f);
                if (player != null)
                {
                    drillRoot.position = player.position;
                    drillRoot.rotation = player.rotation;
                    drillRoot.Rotate(0f, 0f, 960f * elapsed, Space.Self);
                    float fade = t > 0.72f ? Mathf.Lerp(1f, 0f, (t - 0.72f) / 0.28f) : 1f;
                    drillRoot.localScale = Vector3.one * Mathf.Max(0.01f, fade);
                    if (ringTimer >= 0.08f && t < 0.72f)
                    {
                        ringTimer = 0f;
                        StartCoroutine(SpawnShockwaveRing(player.position + Vector3.up * 0.65f, player.forward, themeCol, brightCol, 1.95f));
                    }
                }
                yield return null;
            }

            Destroy(root);
            Destroy(matBolt);
            Destroy(matDrill);
            Destroy(matRing);
        }

        private IEnumerator AnimateBakunetsuMajinVfx(Vector3 origin, Vector3 dir, Color themeCol, float dur)
        {
            GameObject root = new GameObject("ColossalBakunetsuMajin3D");
            root.transform.position = new Vector3(origin.x, 0f, origin.z);
            root.transform.rotation = Quaternion.LookRotation(dir, Vector3.up);

            Color molten = new Color(1.0f, 0.26f, 0.04f, 1f);
            Color solar = new Color(1.0f, 0.90f, 0.28f, 1f);
            Material matBody = MaterialHelper.CreateHdrUnlitMaterial(molten, 3.8f);
            Material matCore = MaterialHelper.CreateHdrUnlitMaterial(solar, 5.2f);
            Material matAura = MaterialHelper.CreateAdditiveVfxMaterial(themeCol, 4.4f, useRing: false);

            StartCoroutine(AnimateRadialZoneWaveVfx(origin + Vector3.up * 0.22f, molten, solar, 12.5f));
            SpawnImpactBurstParticles(origin + Vector3.up * 2.0f, dir, molten, solar, 260);

            // 8.8m 초대형 화염 마신 상반신 + 뿔 + 불타는 두 눈 + 앞쪽으로 내려찍는 거대 용암 쌍주먹!
            Transform majin = new GameObject("FlameMajinPivot").transform;
            majin.SetParent(root.transform, false);
            CreateGodHandPart(PrimitiveType.Cube, "FlameTorso", majin, new Vector3(0f, 4.4f, -1.6f), new Vector3(4.6f, 4.4f, 2.2f), Quaternion.identity, matBody);
            CreateGodHandPart(PrimitiveType.Sphere, "FlameChestCore", majin, new Vector3(0f, 4.6f, -0.55f), new Vector3(2.2f, 2.2f, 0.9f), Quaternion.identity, matCore);
            CreateGodHandPart(PrimitiveType.Sphere, "FlameHead", majin, new Vector3(0f, 7.6f, -1.35f), new Vector3(2.5f, 2.7f, 2.4f), Quaternion.identity, matBody);
            CreateGodHandPart(PrimitiveType.Capsule, "FlameCrownL", majin, new Vector3(-1.35f, 8.9f, -1.3f), new Vector3(0.55f, 1.45f, 0.55f), Quaternion.Euler(0f, 0f, 30f), matCore);
            CreateGodHandPart(PrimitiveType.Capsule, "FlameCrownR", majin, new Vector3(1.35f, 8.9f, -1.3f), new Vector3(0.55f, 1.45f, 0.55f), Quaternion.Euler(0f, 0f, -30f), matCore);
            CreateGodHandPart(PrimitiveType.Sphere, "FlameEyeL", majin, new Vector3(-0.58f, 7.75f, -0.25f), new Vector3(0.45f, 0.26f, 0.26f), Quaternion.identity, matCore);
            CreateGodHandPart(PrimitiveType.Sphere, "FlameEyeR", majin, new Vector3(0.58f, 7.75f, -0.25f), new Vector3(0.45f, 0.26f, 0.26f), Quaternion.identity, matCore);
            CreateGodHandPart(PrimitiveType.Sphere, "FlameShL", majin, new Vector3(-3.1f, 6.0f, -1.4f), new Vector3(2.4f, 2.3f, 2.3f), Quaternion.identity, matBody);
            CreateGodHandPart(PrimitiveType.Sphere, "FlameShR", majin, new Vector3(3.1f, 6.0f, -1.4f), new Vector3(2.4f, 2.3f, 2.3f), Quaternion.identity, matBody);
            Transform fistL = CreateGodHandPart(PrimitiveType.Sphere, "FlameFistL", majin, new Vector3(-2.4f, 3.2f, 1.8f), new Vector3(2.2f, 2.2f, 2.2f), Quaternion.identity, matCore).transform;
            Transform fistR = CreateGodHandPart(PrimitiveType.Sphere, "FlameFistR", majin, new Vector3(2.4f, 3.2f, 1.8f), new Vector3(2.2f, 2.2f, 2.2f), Quaternion.identity, matCore).transform;
            CreateGodHandPart(PrimitiveType.Cylinder, "InfernoColumn", majin, new Vector3(0f, 5.5f, -1.6f), new Vector3(5.6f, 6.2f, 5.6f), Quaternion.identity, matAura);

            float elapsed = 0f;
            while (elapsed < dur)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / dur);
                float grow = SmoothStep01(Mathf.Clamp01(t / 0.20f));
                float fade = t > 0.78f ? Mathf.Lerp(1f, 0f, (t - 0.78f) / 0.22f) : 1f;
                majin.localScale = Vector3.one * Mathf.Max(0.01f, grow * fade);
                majin.localPosition = new Vector3(0f, (1f - grow) * -4.2f, 0f);
                float slam = Mathf.Clamp01((t - 0.40f) / 0.22f);
                fistL.localPosition = Vector3.Lerp(new Vector3(-3.2f, 5.4f, -0.4f), new Vector3(-1.2f, 2.0f, 2.8f), SmoothStep01(slam));
                fistR.localPosition = Vector3.Lerp(new Vector3(3.2f, 5.4f, -0.4f), new Vector3(1.2f, 2.0f, 2.8f), SmoothStep01(slam));
                yield return null;
            }

            Destroy(root);
            Destroy(matBody);
            Destroy(matCore);
            Destroy(matAura);
        }

        private IEnumerator AnimateEternalBlizzardVortexVfx(Transform anchor, Vector3 dir, Color themeCol, Color brightCol, float dur)
        {
            GameObject root = new GameObject("ColossalEternalBlizzard3D");
            Material matIce = MaterialHelper.CreateHdrUnlitMaterial(themeCol, 4.0f);
            Material matFrost = MaterialHelper.CreateHdrUnlitMaterial(Color.white, 4.8f);
            Material matVortex = MaterialHelper.CreateAdditiveVfxMaterial(themeCol, 4.5f, useRing: false);
            Material matRing = MaterialHelper.CreateAdditiveVfxMaterial(brightCol, 4.8f, useRing: true);

            if (anchor != null)
            {
                StartCoroutine(AnimateRadialZoneWaveVfx(anchor.position + Vector3.up * 0.20f, themeCol, Color.white, 12.0f));
                SpawnImpactBurstParticles(anchor.position + Vector3.up * 1.4f, dir, themeCol, Color.white, 240);
            }

            // 10.5m 초대형 빙하 회오리 기둥 + 공전하는 10개 거대 다이아몬드 얼음 결정 + 4중 상승 프로스트 링!
            CreateGodHandPart(PrimitiveType.Cylinder, "GlacierCore", root.transform,
                new Vector3(0f, 5.2f, 0f), new Vector3(2.8f, 5.4f, 2.8f), Quaternion.identity, matVortex);

            Transform[] crystals = new Transform[10];
            for (int i = 0; i < 10; i++)
            {
                crystals[i] = CreateGodHandPart(PrimitiveType.Cube, "IceCrystal_" + i, root.transform,
                    Vector3.zero, new Vector3(0.55f, 2.15f, 0.55f), Quaternion.Euler(24f, i * 36f, 28f), i % 2 == 0 ? matIce : matFrost).transform;
            }
            Transform[] rings = new Transform[4];
            for (int r = 0; r < 4; r++)
            {
                GameObject rq = GameObject.CreatePrimitive(PrimitiveType.Quad);
                Destroy(rq.GetComponent<Collider>());
                rq.transform.SetParent(root.transform, false);
                rq.transform.localPosition = new Vector3(0f, 0.5f + r * 2.3f, 0f);
                rq.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                rq.transform.localScale = Vector3.one * (3.8f + r * 2.1f);
                Renderer rr = rq.GetComponent<Renderer>();
                rr.sharedMaterial = matRing;
                rr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                rings[r] = rq.transform;
            }

            float elapsed = 0f;
            while (elapsed < dur)
            {
                float udt = Time.unscaledDeltaTime;
                elapsed += udt;
                float t = Mathf.Clamp01(elapsed / dur);
                if (anchor != null)
                    root.transform.position = new Vector3(anchor.position.x, 0f, anchor.position.z);

                float scale = t < 0.16f ? SmoothStep01(t / 0.16f) : (t > 0.78f ? Mathf.Lerp(1f, 0f, (t - 0.78f) / 0.22f) : 1f);
                root.transform.localScale = Vector3.one * Mathf.Max(0.01f, scale);

                for (int i = 0; i < crystals.Length; i++)
                {
                    float ang = elapsed * 12f + i * (Mathf.PI * 2f / crystals.Length);
                    float y = ((i * 0.95f + elapsed * 5.2f) % 9.5f) + 0.6f;
                    float rad = 1.6f + (y / 9.5f) * 3.8f;
                    crystals[i].localPosition = new Vector3(Mathf.Cos(ang) * rad, y, Mathf.Sin(ang) * rad);
                    crystals[i].Rotate(140f * udt, 280f * udt, 90f * udt, Space.Self);
                }
                for (int r = 0; r < rings.Length; r++)
                    rings[r].Rotate(0f, 0f, (r % 2 == 0 ? 320f : -360f) * udt, Space.Self);
                yield return null;
            }

            Destroy(root);
            Destroy(matIce);
            Destroy(matFrost);
            Destroy(matVortex);
            Destroy(matRing);
        }

        private IEnumerator AnimateTigerDriveRoarVfx(Vector3 origin, Vector3 dir, Color themeCol, Color brightCol, float dur)
        {
            GameObject root = new GameObject("ColossalTigerDrive3D");
            root.transform.position = origin + Vector3.up * 1.9f;
            root.transform.rotation = Quaternion.LookRotation(dir, Vector3.up);

            Color amber = new Color(1.0f, 0.58f, 0.05f, 1f);
            Color gold = new Color(1.0f, 0.94f, 0.36f, 1f);
            Color crimson = new Color(1.0f, 0.15f, 0.08f, 1f);
            Material matHead = MaterialHelper.CreateHdrUnlitMaterial(amber, 3.8f);
            Material matMane = MaterialHelper.CreateHdrUnlitMaterial(gold, 4.8f);
            Material matEye = MaterialHelper.CreateHdrUnlitMaterial(crimson, 5.2f);

            SpawnImpactBurstParticles(origin + Vector3.up * 1.8f, dir, amber, gold, 220);

            // 6.5m 포효하는 황금 호랑이 헤드(두개골 + 턱 + 송곳니 + 붉은 눈 + 12갈기 스파이크!)
            Transform head = new GameObject("TigerHeadPivot").transform;
            head.SetParent(root.transform, false);
            CreateGodHandPart(PrimitiveType.Sphere, "Skull", head, new Vector3(0f, 0.4f, 0f), new Vector3(3.4f, 3.1f, 3.8f), Quaternion.identity, matHead);
            CreateGodHandPart(PrimitiveType.Cube, "SnoutUpper", head, new Vector3(0f, 0.25f, 2.2f), new Vector3(2.2f, 1.15f, 2.1f), Quaternion.identity, matHead);
            Transform lowerJaw = CreateGodHandPart(PrimitiveType.Cube, "JawLower", head, new Vector3(0f, -1.15f, 2.0f), new Vector3(1.9f, 0.72f, 1.9f), Quaternion.Euler(24f, 0f, 0f), matHead).transform;
            CreateGodHandPart(PrimitiveType.Cube, "FangUL", head, new Vector3(-0.72f, -0.35f, 2.95f), new Vector3(0.24f, 0.95f, 0.24f), Quaternion.identity, matMane);
            CreateGodHandPart(PrimitiveType.Cube, "FangUR", head, new Vector3(0.72f, -0.35f, 2.95f), new Vector3(0.24f, 0.95f, 0.24f), Quaternion.identity, matMane);
            CreateGodHandPart(PrimitiveType.Sphere, "EyeL", head, new Vector3(-0.92f, 0.92f, 1.65f), new Vector3(0.58f, 0.34f, 0.34f), Quaternion.Euler(0f, 0f, -18f), matEye);
            CreateGodHandPart(PrimitiveType.Sphere, "EyeR", head, new Vector3(0.92f, 0.92f, 1.65f), new Vector3(0.58f, 0.34f, 0.34f), Quaternion.Euler(0f, 0f, 18f), matEye);
            for (int m = 0; m < 12; m++)
            {
                float ang = m * (Mathf.PI * 2f / 12f);
                CreateGodHandPart(PrimitiveType.Cube, "Mane_" + m, head,
                    new Vector3(Mathf.Cos(ang) * 2.55f, 0.4f + Mathf.Sin(ang) * 2.35f, -0.4f),
                    new Vector3(0.55f, 1.95f, 0.85f),
                    Quaternion.Euler(-22f, 0f, ang * Mathf.Rad2Deg - 90f),
                    m % 2 == 0 ? matMane : matHead);
            }

            // 4연속 초음속 마하 충격파 링
            for (int r = 0; r < 4; r++)
                StartCoroutine(SpawnShockwaveRing(origin + Vector3.up * 1.5f + dir * (1.2f + r * 1.4f), dir, amber, gold, 2.4f + r * 0.45f));

            float elapsed = 0f;
            while (elapsed < dur)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / dur);
                float grow = SmoothStep01(Mathf.Clamp01(t / 0.18f));
                float fade = t > 0.72f ? Mathf.Lerp(1f, 0f, (t - 0.72f) / 0.28f) : 1f;
                head.localScale = Vector3.one * Mathf.Max(0.01f, grow * fade);
                head.localPosition = new Vector3(0f, Mathf.Sin(elapsed * 18f) * 0.12f, Mathf.Lerp(0.5f, 14.5f, Mathf.Pow(t, 1.45f)));
                lowerJaw.localRotation = Quaternion.Euler(18f + Mathf.Sin(elapsed * 22f) * 14f, 0f, 0f);
                yield return null;
            }

            Destroy(root);
            Destroy(matHead);
            Destroy(matMane);
            Destroy(matEye);
        }

        private IEnumerator AnimateTenkuuOtoshiGalaxyVfx(Vector3 origin, Vector3 dir, Color themeCol, Color brightCol, float dur)
        {
            GameObject root = new GameObject("ColossalTenkuuOtoshi3D");
            root.transform.position = new Vector3(origin.x, 0f, origin.z);

            Color cosmic = new Color(0.45f, 0.32f, 1.0f, 1f);
            Color starGold = new Color(0.85f, 0.94f, 1.0f, 1f);
            Material matBeam = MaterialHelper.CreateAdditiveVfxMaterial(cosmic, 4.6f, useRing: false);
            Material matStar = MaterialHelper.CreateHdrUnlitMaterial(starGold, 5.2f);
            Material matNebula = MaterialHelper.CreateAdditiveVfxMaterial(themeCol, 4.8f, useRing: true);

            StartCoroutine(AnimateRadialZoneWaveVfx(origin + Vector3.up * 0.22f, cosmic, starGold, 13.0f));
            SpawnImpactBurstParticles(origin + Vector3.up * 2.2f, Vector3.up, cosmic, starGold, 260);

            // 18m 우주 성광 기둥 + 상공 14m 거대 은하수 소용돌이!
            CreateGodHandPart(PrimitiveType.Cylinder, "CosmicBeam", root.transform,
                new Vector3(0f, 9.0f, 0f), new Vector3(3.4f, 9.5f, 3.4f), Quaternion.identity, matBeam);

            GameObject galaxyDisc = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(galaxyDisc.GetComponent<Collider>());
            galaxyDisc.transform.SetParent(root.transform, false);
            galaxyDisc.transform.localPosition = new Vector3(0f, 9.5f, 0f);
            galaxyDisc.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            galaxyDisc.transform.localScale = Vector3.one * 15.0f;
            Renderer gr = galaxyDisc.GetComponent<Renderer>();
            gr.sharedMaterial = matNebula;
            gr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // 6개의 빛나는 우주 행성·유성이 하늘에서 나선형으로 낙하!
            Transform[] planets = new Transform[6];
            for (int i = 0; i < 6; i++)
            {
                planets[i] = CreateGodHandPart(PrimitiveType.Sphere, "Planet_" + i, root.transform,
                    Vector3.zero, Vector3.one * (0.85f + (i % 3) * 0.35f), Quaternion.identity, i % 2 == 0 ? matStar : matBeam).transform;
            }

            float elapsed = 0f;
            while (elapsed < dur)
            {
                float udt = Time.unscaledDeltaTime;
                elapsed += udt;
                float t = Mathf.Clamp01(elapsed / dur);
                float fade = t > 0.78f ? Mathf.Lerp(1f, 0f, (t - 0.78f) / 0.22f) : 1f;
                root.transform.localScale = Vector3.one * Mathf.Max(0.01f, fade);
                galaxyDisc.transform.Rotate(0f, 0f, 180f * udt, Space.Self);

                for (int i = 0; i < planets.Length; i++)
                {
                    float ang = elapsed * 9f + i * (Mathf.PI * 2f / planets.Length);
                    float y = Mathf.Lerp(10.5f, 1.4f, SmoothStep01(Mathf.Clamp01(t * 1.25f)));
                    float rad = Mathf.Lerp(6.8f, 0.5f, SmoothStep01(Mathf.Clamp01(t * 1.25f)));
                    planets[i].localPosition = new Vector3(Mathf.Cos(ang) * rad, y, Mathf.Sin(ang) * rad);
                }
                yield return null;
            }

            Destroy(root);
            Destroy(matBeam);
            Destroy(matStar);
            Destroy(matNebula);
        }

        private IEnumerator AnimateWolfLegendSlashVfx(Transform player, Vector3 dir, Color themeCol, Color brightCol, float dur)
        {
            GameObject root = new GameObject("ColossalWolfLegend3D");
            Material matSlash = MaterialHelper.CreateHdrUnlitMaterial(brightCol, 5.2f);
            Material matAura = MaterialHelper.CreateAdditiveVfxMaterial(themeCol, 4.6f, useRing: false);

            Vector3 basePos = player != null ? player.position : Vector3.zero;
            SpawnImpactBurstParticles(basePos + Vector3.up * 1.2f, dir, themeCol, Color.white, 220);

            // 8m 거대 3중 네온 늑대 발톱 할퀴기 아크 + 초음속 늑대 오라 콘!
            Transform clawGroup = new GameObject("WolfClaws").transform;
            clawGroup.SetParent(root.transform, false);
            for (int c = -1; c <= 1; c++)
            {
                CreateGodHandPart(PrimitiveType.Cube, "ClawArc_" + c, clawGroup,
                    new Vector3(c * 1.15f, 1.85f + Mathf.Abs(c) * -0.25f, 2.2f),
                    new Vector3(0.42f, 6.2f, 2.2f),
                    Quaternion.Euler(36f, 0f, c * -26f),
                    c == 0 ? matSlash : matAura);
            }
            Transform auraCone = CreateGodHandPart(PrimitiveType.Capsule, "WolfAura", root.transform,
                new Vector3(0f, 1.2f, -0.4f), new Vector3(2.8f, 3.2f, 2.8f), Quaternion.Euler(90f, 0f, 0f), matAura).transform;

            float elapsed = 0f;
            float ringTimer = 0f;
            while (elapsed < dur)
            {
                float udt = Time.unscaledDeltaTime;
                elapsed += udt;
                ringTimer += udt;
                float t = Mathf.Clamp01(elapsed / dur);
                if (player != null)
                {
                    root.transform.position = player.position;
                    root.transform.rotation = Quaternion.LookRotation(dir, Vector3.up);
                }
                float scale = t < 0.18f ? SmoothStep01(t / 0.18f) : (t > 0.76f ? Mathf.Lerp(1f, 0f, (t - 0.76f) / 0.24f) : 1f);
                root.transform.localScale = Vector3.one * Mathf.Max(0.01f, scale);
                clawGroup.localPosition = new Vector3(0f, 0f, Mathf.Lerp(-0.5f, 5.2f, t));
                auraCone.Rotate(0f, 480f * udt, 0f, Space.Self);

                if (ringTimer >= 0.12f && player != null && t < 0.75f)
                {
                    ringTimer = 0f;
                    StartCoroutine(SpawnShockwaveRing(player.position + Vector3.up * 1.1f, dir, themeCol, brightCol, 2.1f));
                }
                yield return null;
            }

            Destroy(root);
            Destroy(matSlash);
            Destroy(matAura);
        }

        private IEnumerator AnimateBananaSolarArcVfx(Vector3 origin, Vector3 dir, Color themeCol, Color brightCol, float dur)
        {
            GameObject root = new GameObject("ColossalSolarCrescent3D");
            root.transform.position = origin + Vector3.up * 1.15f;
            root.transform.rotation = Quaternion.LookRotation(dir, Vector3.up);

            Material matArc = MaterialHelper.CreateHdrUnlitMaterial(themeCol, 4.6f);
            Material matCore = MaterialHelper.CreateHdrUnlitMaterial(brightCol, 5.2f);
            SpawnImpactBurstParticles(origin + Vector3.up * 1.1f, dir, themeCol, brightCol, 180);

            // 9.5m 황금 태양 초승달 곡선 블레이드(12세그먼트 아크)
            Transform arcPivot = new GameObject("SolarArcPivot").transform;
            arcPivot.SetParent(root.transform, false);
            for (int i = 0; i < 12; i++)
            {
                float frac = i / 11f;
                float ang = Mathf.Lerp(-85f, 85f, frac) * Mathf.Deg2Rad;
                float rad = 4.6f;
                float thick = Mathf.Sin(frac * Mathf.PI) * 0.85f + 0.18f;
                CreateGodHandPart(PrimitiveType.Cube, "ArcSeg_" + i, arcPivot,
                    new Vector3(Mathf.Sin(ang) * rad, 0.2f, Mathf.Cos(ang) * rad - 1.2f),
                    new Vector3(1.15f, thick * 0.45f, thick),
                    Quaternion.Euler(0f, ang * Mathf.Rad2Deg, 16f),
                    i % 2 == 0 ? matArc : matCore);
            }
            for (int r = 0; r < 3; r++)
                StartCoroutine(SpawnShockwaveRing(origin + Vector3.up * 1.0f + dir * (r * 1.2f), dir, themeCol, brightCol, 2.1f + r * 0.4f));

            float elapsed = 0f;
            while (elapsed < dur)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / dur);
                float scale = t < 0.18f ? SmoothStep01(t / 0.18f) : (t > 0.72f ? Mathf.Lerp(1f, 0f, (t - 0.72f) / 0.28f) : 1f);
                arcPivot.localScale = Vector3.one * Mathf.Max(0.01f, scale);
                arcPivot.localRotation = Quaternion.Euler(0f, Mathf.Lerp(-50f, 110f, t), 14f);
                arcPivot.localPosition = new Vector3(0f, 0f, t * 7.5f);
                yield return null;
            }

            Destroy(root);
            Destroy(matArc);
            Destroy(matCore);
        }

        private IEnumerator AnimateLightningAccelVfx(Transform player, Vector3 dir, Color themeCol, Color brightCol, float dur)
        {
            GameObject root = new GameObject("ColossalLightningAccel3D");
            Color boltGold = new Color(1.0f, 0.94f, 0.28f, 1f);
            Material matCyan = MaterialHelper.CreateHdrUnlitMaterial(brightCol, 5.2f);
            Material matGold = MaterialHelper.CreateHdrUnlitMaterial(boltGold, 5.0f);
            Material matRing = MaterialHelper.CreateAdditiveVfxMaterial(themeCol, 4.8f, useRing: true);

            Vector3 origin = player != null ? player.position : Vector3.zero;
            StartCoroutine(AnimateRadialZoneWaveVfx(origin + Vector3.up * 0.22f, themeCol, boltGold, 11.5f));
            SpawnImpactBurstParticles(origin + Vector3.up * 1.2f, dir, themeCol, boltGold, 220);

            // 전방·주변 6연발 14m 초대형 하늘 낙뢰 기둥!
            Transform bolts = new GameObject("AccelSkyBolts").transform;
            bolts.SetParent(root.transform, false);
            bolts.position = origin;
            for (int b = 0; b < 6; b++)
            {
                float ang = b * (Mathf.PI * 2f / 6f);
                Vector3 bOff = new Vector3(Mathf.Cos(ang) * 3.8f, 0f, Mathf.Sin(ang) * 3.8f) + dir * (b * 1.1f);
                for (int seg = 0; seg < 4; seg++)
                {
                    CreateGodHandPart(PrimitiveType.Cube, "Bolt_" + b + "_" + seg, bolts,
                        bOff + new Vector3(UnityEngine.Random.Range(-0.55f, 0.55f), 1.8f + seg * 3.2f, UnityEngine.Random.Range(-0.55f, 0.55f)),
                        new Vector3(0.30f, 3.6f, 0.30f),
                        Quaternion.Euler(UnityEngine.Random.Range(-18f, 18f), 0f, UnityEngine.Random.Range(-18f, 18f)),
                        b % 2 == 0 ? matCyan : matGold);
                }
            }

            // 사비 전신을 감싸며 따라다니는 초광속 번개 아크 6줄기 + 회전 전류 링!
            Transform follow = new GameObject("LightningFollowAura").transform;
            follow.SetParent(root.transform, false);
            Transform[] arcs = new Transform[6];
            for (int i = 0; i < 6; i++)
            {
                arcs[i] = CreateGodHandPart(PrimitiveType.Cube, "SpeedArc_" + i, follow,
                    Vector3.zero, new Vector3(0.18f, 2.2f, 0.18f), Quaternion.identity, i % 2 == 0 ? matCyan : matGold).transform;
            }
            GameObject ring = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(ring.GetComponent<Collider>());
            ring.transform.SetParent(follow, false);
            ring.transform.localPosition = new Vector3(0f, 0.18f, 0f);
            ring.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            ring.transform.localScale = Vector3.one * 4.4f;
            ring.GetComponent<Renderer>().sharedMaterial = matRing;
            ring.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            float elapsed = 0f;
            float ringTimer = 0f;
            while (elapsed < dur)
            {
                float udt = Time.unscaledDeltaTime;
                elapsed += udt;
                ringTimer += udt;
                float t = Mathf.Clamp01(elapsed / dur);
                bolts.gameObject.SetActive(t < 0.24f);

                if (player != null)
                {
                    follow.position = player.position;
                    float fade = t > 0.82f ? Mathf.Lerp(1f, 0f, (t - 0.82f) / 0.18f) : 1f;
                    follow.localScale = Vector3.one * Mathf.Max(0.01f, fade);
                    ring.transform.Rotate(0f, 0f, 520f * udt, Space.Self);
                    for (int i = 0; i < arcs.Length; i++)
                    {
                        float a = elapsed * 20f + i * (Mathf.PI / 3f);
                        arcs[i].localPosition = new Vector3(Mathf.Cos(a) * 1.05f, 1.1f + Mathf.Sin(a * 2f) * 0.35f, Mathf.Sin(a) * 1.05f);
                        arcs[i].localRotation = Quaternion.Euler(UnityEngine.Random.Range(-45f, 45f), a * 57f, UnityEngine.Random.Range(-45f, 45f));
                    }
                    if (ringTimer >= 0.14f && t < 0.80f)
                    {
                        ringTimer = 0f;
                        StartCoroutine(SpawnShockwaveRing(player.position + Vector3.up * 0.9f, player.forward, themeCol, boltGold, 1.65f));
                    }
                }
                yield return null;
            }

            Destroy(root);
            Destroy(matCyan);
            Destroy(matGold);
            Destroy(matRing);
        }

        private IEnumerator AnimateHeavensTimeClockVfx(Vector3 origin, Color themeCol, Color brightCol, float dur)
        {
            GameObject root = new GameObject("ColossalHeavensTimeClock3D");
            root.transform.position = new Vector3(origin.x, 0.18f, origin.z);

            Material matGold = MaterialHelper.CreateHdrUnlitMaterial(themeCol, 4.6f);
            Material matDome = MaterialHelper.CreateAdditiveVfxMaterial(themeCol, 3.2f, useRing: false);
            Material matRing = MaterialHelper.CreateAdditiveVfxMaterial(brightCol, 4.8f, useRing: true);

            StartCoroutine(AnimateRadialZoneWaveVfx(origin + Vector3.up * 0.22f, themeCol, brightCol, 15.0f));
            SpawnImpactBurstParticles(origin + Vector3.up * 1.5f, Vector3.up, themeCol, Color.white, 180);

            // 15m 거대 황금 천체 시계판 + 12시 눈금 + 회전 시침/분침 + 시간 정지 돔!
            GameObject dial = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(dial.GetComponent<Collider>());
            dial.transform.SetParent(root.transform, false);
            dial.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            dial.transform.localScale = Vector3.one * 15.5f;
            Renderer dr = dial.GetComponent<Renderer>();
            dr.sharedMaterial = matRing;
            dr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            for (int h = 0; h < 12; h++)
            {
                float ang = h * (Mathf.PI * 2f / 12f);
                CreateGodHandPart(PrimitiveType.Cube, "Hour_" + h, root.transform,
                    new Vector3(Mathf.Cos(ang) * 6.4f, 0.10f, Mathf.Sin(ang) * 6.4f),
                    new Vector3(0.32f, 0.22f, h % 3 == 0 ? 1.55f : 0.85f),
                    Quaternion.Euler(0f, -ang * Mathf.Rad2Deg + 90f, 0f), matGold);
            }
            Transform handLong = CreateGodHandPart(PrimitiveType.Cube, "MinuteHand", root.transform,
                new Vector3(0f, 0.16f, 2.8f), new Vector3(0.28f, 0.22f, 5.8f), Quaternion.identity, matGold).transform;
            Transform handShort = CreateGodHandPart(PrimitiveType.Cube, "HourHand", root.transform,
                new Vector3(0f, 0.16f, 1.9f), new Vector3(0.42f, 0.22f, 3.8f), Quaternion.identity, matGold).transform;
            Transform dome = CreateGodHandPart(PrimitiveType.Sphere, "TimeFreezeDome", root.transform,
                Vector3.zero, Vector3.one * 14.0f, Quaternion.identity, matDome).transform;

            float elapsed = 0f;
            while (elapsed < dur)
            {
                float udt = Time.unscaledDeltaTime;
                elapsed += udt;
                float t = Mathf.Clamp01(elapsed / dur);
                float grow = SmoothStep01(Mathf.Clamp01(t / 0.15f));
                float fade = t > 0.78f ? Mathf.Lerp(1f, 0f, (t - 0.78f) / 0.22f) : 1f;
                root.transform.localScale = Vector3.one * Mathf.Max(0.01f, grow * fade);
                dial.transform.Rotate(0f, 0f, 40f * udt, Space.Self);
                handLong.RotateAround(root.transform.position, Vector3.up, 280f * udt * (1f - t * 0.85f));
                handShort.RotateAround(root.transform.position, Vector3.up, -85f * udt * (1f - t * 0.85f));
                dome.localScale = Vector3.one * Mathf.Lerp(2.0f, 16.5f, SmoothStep01(Mathf.Clamp01(t / 0.35f)));
                yield return null;
            }

            Destroy(root);
            Destroy(matGold);
            Destroy(matDome);
            Destroy(matRing);
        }

        private IEnumerator AnimateWindGodsCycloneVfx(Transform player, Color themeCol, Color brightCol, float dur)
        {
            GameObject root = new GameObject("ColossalWindGodsCyclone3D");
            Material matRing = MaterialHelper.CreateAdditiveVfxMaterial(themeCol, 4.8f, useRing: true);
            Material matBlade = MaterialHelper.CreateHdrUnlitMaterial(brightCol, 4.2f);

            if (player != null)
            {
                StartCoroutine(AnimateRadialZoneWaveVfx(player.position + Vector3.up * 0.22f, themeCol, brightCol, 12.0f));
                SpawnImpactBurstParticles(player.position + Vector3.up * 1.4f, Vector3.up, themeCol, brightCol, 200);
            }

            // 10m 높이 5단 에메랄드 태풍 회오리 + 4개의 고속 회전 바람 칼날!
            Transform[] rings = new Transform[5];
            for (int r = 0; r < 5; r++)
            {
                GameObject rq = GameObject.CreatePrimitive(PrimitiveType.Quad);
                Destroy(rq.GetComponent<Collider>());
                rq.transform.SetParent(root.transform, false);
                rq.transform.localPosition = new Vector3(0f, 0.5f + r * 2.1f, 0f);
                rq.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                rq.transform.localScale = Vector3.one * (3.5f + r * 2.0f);
                Renderer rr = rq.GetComponent<Renderer>();
                rr.sharedMaterial = matRing;
                rr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                rings[r] = rq.transform;
            }
            Transform[] blades = new Transform[4];
            for (int b = 0; b < 4; b++)
            {
                blades[b] = CreateGodHandPart(PrimitiveType.Cube, "WindBlade_" + b, root.transform,
                    Vector3.zero, new Vector3(0.45f, 3.6f, 1.35f), Quaternion.Euler(28f, b * 90f, 18f), matBlade).transform;
            }

            float elapsed = 0f;
            while (elapsed < dur)
            {
                float udt = Time.unscaledDeltaTime;
                elapsed += udt;
                float t = Mathf.Clamp01(elapsed / dur);
                if (player != null)
                    root.transform.position = new Vector3(player.position.x, 0f, player.position.z);
                float scale = t < 0.16f ? SmoothStep01(t / 0.16f) : (t > 0.78f ? Mathf.Lerp(1f, 0f, (t - 0.78f) / 0.22f) : 1f);
                root.transform.localScale = Vector3.one * Mathf.Max(0.01f, scale);
                for (int r = 0; r < rings.Length; r++)
                    rings[r].Rotate(0f, 0f, (r % 2 == 0 ? 480f : -520f) * udt, Space.Self);
                for (int b = 0; b < blades.Length; b++)
                {
                    float ang = elapsed * 13f + b * (Mathf.PI * 0.5f);
                    float y = 1.6f + b * 1.7f;
                    float rad = 2.4f + b * 0.75f;
                    blades[b].localPosition = new Vector3(Mathf.Cos(ang) * rad, y, Mathf.Sin(ang) * rad);
                    blades[b].Rotate(0f, 420f * udt, 0f, Space.Self);
                }
                yield return null;
            }

            Destroy(root);
            Destroy(matRing);
            Destroy(matBlade);
        }

        private static float SmoothStep01(float x)
        {
            x = Mathf.Clamp01(x);
            return x * x * (3f - 2f * x);
        }

        private IEnumerator AnimateIllusionBallsVfx(Transform player, SoccerBall ball, Color themeCol, float dur)
        {
            GameObject root = new GameObject("IllusionBallsColossal3D");
            Material mat = MaterialHelper.CreateHdrUnlitMaterial(themeCol, 4.0f);
            Material matHalo = MaterialHelper.CreateAdditiveVfxMaterial(themeCol, 4.5f, useRing: true);
            Transform[] orbs = new Transform[6];
            for (int i = 0; i < 6; i++)
            {
                orbs[i] = CreateGodHandPart(PrimitiveType.Sphere, "Orb_" + i, root.transform,
                    Vector3.zero, Vector3.one * 0.62f, Quaternion.identity, mat).transform;
            }
            GameObject ring = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(ring.GetComponent<Collider>());
            ring.transform.SetParent(root.transform, false);
            ring.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            ring.transform.localScale = Vector3.one * 4.8f;
            Renderer rr = ring.GetComponent<Renderer>();
            rr.sharedMaterial = matHalo;
            rr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            float elapsed = 0f;
            while (elapsed < dur && player != null)
            {
                elapsed += Time.unscaledDeltaTime;
                Vector3 center = ball != null ? ball.transform.position : (player.position + player.forward * 0.6f + Vector3.up * 0.25f);
                ring.transform.position = new Vector3(center.x, 0.16f, center.z);
                ring.transform.Rotate(0f, 0f, 320f * Time.unscaledDeltaTime, Space.Self);
                for (int i = 0; i < orbs.Length; i++)
                {
                    float ang = elapsed * 11.5f + i * (Mathf.PI * 2f / orbs.Length);
                    orbs[i].position = new Vector3(center.x + Mathf.Cos(ang) * 1.75f, 0.52f + Mathf.Sin(ang * 2f) * 0.28f, center.z + Mathf.Sin(ang) * 1.75f);
                }
                yield return null;
            }

            Destroy(root);
            Destroy(mat);
            Destroy(matHalo);
        }

        private IEnumerator AnimatePhantomRunnersVfx(Transform player, Color themeCol, float dur)
        {
            GameObject root = new GameObject("BunshinPhantomsColossal3D");
            Material mat = MaterialHelper.CreateHdrUnlitMaterial(themeCol, 3.6f);
            Transform[] phantoms = new Transform[4];
            for (int i = 0; i < 4; i++)
            {
                phantoms[i] = CreateGodHandPart(PrimitiveType.Capsule, "Phantom_" + i, root.transform,
                    Vector3.zero, new Vector3(0.75f, 1.15f, 0.75f), Quaternion.identity, mat).transform;
            }

            float elapsed = 0f;
            while (elapsed < dur && player != null)
            {
                elapsed += Time.unscaledDeltaTime;
                float weave = Mathf.Sin(elapsed * 13f) * 0.85f + 1.45f;
                Vector3 p = player.position + Vector3.up * 1.05f;
                phantoms[0].position = p - player.right * weave - player.forward * 0.45f;
                phantoms[1].position = p + player.right * weave - player.forward * 0.45f;
                phantoms[2].position = p - player.right * (weave * 1.75f) - player.forward * 1.35f;
                phantoms[3].position = p + player.right * (weave * 1.75f) - player.forward * 1.35f;
                yield return null;
            }

            Destroy(root);
            Destroy(mat);
        }

        private IEnumerator AnimateRadialZoneWaveVfx(Vector3 center, Color themeCol, Color brightCol, float maxRadius)
        {
            GameObject ring = GameObject.CreatePrimitive(PrimitiveType.Quad);
            ring.name = "HissatsuZoneWave";
            Destroy(ring.GetComponent<Collider>());
            ring.transform.position = center;
            ring.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            Material mat = MaterialHelper.CreateAdditiveVfxMaterial(themeCol, 4.2f, useRing: true);
            Renderer r = ring.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            float dur = 0.78f;
            float elapsed = 0f;
            while (elapsed < dur)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / dur);
                float rad = Mathf.Lerp(0.8f, maxRadius * 2.0f, 1f - (1f - t) * (1f - t));
                ring.transform.localScale = Vector3.one * rad;
                Color c = Color.Lerp(brightCol, themeCol, t) * (3.8f * (1f - t));
                c.a = 1f - t;
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", c);
                if (mat.HasProperty("_Color")) mat.SetColor("_Color", c);
                yield return null;
            }

            Destroy(ring);
            Destroy(mat);
        }

        private IEnumerator AnimateSpeedAuraFollowVfx(Transform player, Color themeCol, Color brightCol, float dur)
        {
            GameObject root = new GameObject("HissatsuSpeedAura3D");
            Material mat = MaterialHelper.CreateAdditiveVfxMaterial(themeCol, 4.0f, useRing: true);
            Transform ring = GameObject.CreatePrimitive(PrimitiveType.Quad).transform;
            Destroy(ring.GetComponent<Collider>());
            ring.SetParent(root.transform, false);
            ring.localRotation = Quaternion.Euler(90f, 0f, 0f);
            ring.localScale = Vector3.one * 2.4f;
            Renderer r = ring.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            float elapsed = 0f;
            while (elapsed < dur && player != null)
            {
                elapsed += Time.unscaledDeltaTime;
                root.transform.position = player.position + Vector3.up * 0.16f;
                ring.Rotate(0f, 0f, 360f * Time.unscaledDeltaTime, Space.Self);
                float pulse = 2.0f + Mathf.Sin(elapsed * 18f) * 0.35f;
                ring.localScale = Vector3.one * pulse;
                yield return null;
            }

            Destroy(root);
            Destroy(mat);
        }

        private Material _cachedTurfSprayMat;

        /// <summary>
        /// 드리블 발 터치(Impulse) 순간 축구화 스터드에서 튀어 오르는 잔디 파편 파티클 버스트!
        /// </summary>
        public void SpawnDribbleTurfSprayVfx(Vector3 footPos, Vector3 kickDir, float intensity01 = 0.7f, bool isSprintKnockOn = false)
        {
            if (_cachedTurfSprayMat == null)
            {
                _cachedTurfSprayMat = MaterialHelper.CreateLitMaterial(
                    new Color(0.24f, 0.56f, 0.16f),
                    smoothness: 0.12f,
                    metallic: 0.0f);
            }

            Vector3 flatDir = new Vector3(kickDir.x, 0f, kickDir.z);
            if (flatDir.sqrMagnitude < 0.001f) flatDir = Vector3.forward;
            flatDir.Normalize();

            // 잔디 파편이 발차기 반대·위쪽 비스듬히 튀도록 원뿔 정렬
            Vector3 sprayDir = (-flatDir * 0.65f + Vector3.up * 0.76f).normalized;

            GameObject go = new GameObject("DribbleTurfSprayVfx");
            go.transform.position = new Vector3(footPos.x, 0.06f, footPos.z);
            go.transform.rotation = Quaternion.LookRotation(sprayDir, Vector3.up);

            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            float t = Mathf.Clamp01(intensity01);
            int burstCount = isSprintKnockOn
                ? Mathf.RoundToInt(Mathf.Lerp(12f, 20f, t))
                : Mathf.RoundToInt(Mathf.Lerp(6f, 12f, t));

            var main = ps.main;
            main.duration = 0.45f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.22f, isSprintKnockOn ? 0.52f : 0.38f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(isSprintKnockOn ? 2.4f : 1.4f, isSprintKnockOn ? 5.2f : 3.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.032f, isSprintKnockOn ? 0.075f : 0.055f);
            main.gravityModifier = 1.65f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.22f, 0.58f, 0.14f, 1f),
                new Color(0.32f, 0.25f, 0.14f, 1f));
            main.stopAction = ParticleSystemStopAction.Destroy;

            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)burstCount) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = isSprintKnockOn ? 34f : 28f;
            shape.radius = 0.08f;

            var sizeOverLife = ps.sizeOverLifetime;
            sizeOverLife.enabled = true;
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.15f));

            ParticleSystemRenderer psr = go.GetComponent<ParticleSystemRenderer>();
            psr.sharedMaterial = _cachedTurfSprayMat;
            psr.renderMode = ParticleSystemRenderMode.Billboard;
            psr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            ps.Play();
            Destroy(go, 0.85f);
        }

        private IEnumerator AnimateMultiRingChargeVfx(Vector3 origin, Vector3 dir, Color themeCol, Color brightCol)
        {
            for (int i = 0; i < 3; i++)
            {
                StartCoroutine(SpawnShockwaveRing(origin + dir * (i * 0.55f), dir, themeCol, brightCol, 1.15f + i * 0.25f));
                yield return new WaitForSecondsRealtime(0.08f);
            }
        }

        #endregion
    }
}

