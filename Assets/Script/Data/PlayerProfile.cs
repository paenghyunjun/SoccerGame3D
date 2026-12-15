using System;
using UnityEngine;

namespace Soccer3D.Data
{
    public enum PreferredFoot
    {
        Right = 0,
        Left = 1
    }

    public enum HairStyleType
    {
        ShortCrop = 0,       // 깔끔한 숏컷
        SpikyCrest = 1,      // 스파이키 크레스트 (호날두풍)
        BigAfro = 2,         // 빅 아프로 (마르셀루/펠라이니풍)
        TopKnotPonytail = 3, // 포니테일 탑노트 (즐라탄/베일풍)
        LongDreads = 4,      // 장발 드레드 (호나우지뉴/굴리트풍)
        Mohawk = 5,          // 모히칸 (비달/발로텔리풍)
        SidePart = 6,        // 가르마 투블럭 (손흥민/베컴풍)
        HeadbandLong = 7     // 헤어밴드 장발 (홀란/그리즈만풍)
    }

    public enum ShotType
    {
        Normal = 0,
        FinesseCurve = 1,
        OverheadKick = 2,
        AcrobaticVolley = 3,
        LobPass = 4,
        CloneShot = 5,
        FireTornado = 6,
        ChipShot = 7,
        LowDriven = 8,
        HissatsuSuper = 9
    }

    public enum SkillMoveType
    {
        None = 0,
        BallRoll = 1,          // 볼롤 / 사이드 스텝 (1성+)
        LaCroqueta = 2,        // 라 크로케타 (팬텀 드리블, 4성+)
        MarseilleRoulette = 3, // 마르세유 턴 / 룰렛 (3성+)
        Stepover = 4,          // 스텝오버 (헛다리 짚기, 2성+)
        HeelToHeel = 5,        // 힐투힐 플릭 (3성+)
        BodyFeint = 6,         // 바디 페인트 (2성+)
        DragBack = 7,          // 드래그 백 (3성+)
        BerbatovSpin = 8,      // 베르바토프 / 맥기디 스핀 (4성+)
        Elastico = 9,          // 엘라스티코 (5성 전용)
        ScoopTurn = 10         // 스쿱 턴 / 4~5성 슛 페이크 컷
    }

    public enum AcceleRateType
    {
        Controlled = 0,
        Explosive = 1,
        Lengthy = 2
    }

    public enum DribbleTouchKind
    {
        OutsidePush = 0,
        InsideCut = 1,
        SoleRoll = 2,
        KnockOnKick = 3,
        DragBack = 4
    }

    public enum HissatsuCategory
    {
        Shot = 0,
        Dribble = 1,
        Pass = 2,
        Defense = 3,
        Goalkeeper = 4
    }

    public enum HissatsuHitReactionType
    {
        None = 0,
        WallSlamKnockdown = 1, // 벽/충격파 강타 -> 공중으로 날아가며 뒤로 나동그라짐
        IceFrozenStatue = 2,   // 절대영도 빙결 -> 거대 3D 얼음 블록 속에 갇혀 덜덜 떨며 동결
        ElectroShock = 3,      // 초음속 감전 -> 번개 아크에 경련 후 쓰러짐
        FlameBlast = 4,        // 화산 폭발 -> 불꽃에 휩싸여 회전하며 날아감
        TimeFreezePause = 5,   // 시간 정지 -> 황금 시간 링 속에 정지
        CycloneBlown = 6       // 태풍/천공 돌풍 -> 공중으로 떠올라 빙글빙글 밀려남
    }

    public enum PlayerHissatsuType
    {
        None = 0,
        // 현재 베스트 11 (2025 월드 XI)
        WolfLegend = 1,       // #9 킬리안 음바페 — 울프 레전드 (돌파+슛)
        IllusionBall = 2,     // #10 우스만 뎀벨레 — 일루전 볼 (드리블)
        BananaShot = 3,       // #19 라민 야말 — 바나나 슛 (극강 감아차기)
        EmperorPenguin2 = 4,  // #5 주드 벨링엄 — 황제 펭귄 2호 (슛)
        HeavensTime = 5,      // #8 페드리 — 헤븐즈 타임 (탈압박)
        WindGodsDance = 6,    // #17 비티냐 — 풍신의 춤 (탈압박/밀어내기)
        EternalBlizzard = 7,  // #20 콜 파머 — 이터널 블리자드 (얼음 왼발 슛)
        ShippuuDash = 8,      // #25 누누 멘데스 — 질풍 대시 (스피드 돌파/추격)
        TheWall = 9,          // #4 버질 반 다이크 — 더 월 (거대 암벽 블록)
        KillerSlide = 10,     // #2 아슈라프 하키미 — 킬러 슬라이드 (광속 클린 태클)
        MajinTheHand = 11,    // #99 돈나룸마 — 마신 더 핸드 (거대 마신 GK 선방)
        // 옛날 베스트 11 (발롱도르 드림팀)
        BakunetsuStorm = 12,  // #9 호나우두 R9 — 폭열 스톰 (화염 대폭발 슛)
        FireTornado = 13,     // #7 크리스티아누 호날두 — 파이어 토네이도 (공중 화염 회오리 슛)
        GodKnows = 14,        // #30 리오넬 메시 — 갓 노우즈 (황금 날개 왼발 슛)
        BunshinFeint = 15,    // #19 디에고 마라도나 — 분신 페이크 (잔상 단독 돌파)
        LightningAccel = 16,  // #6 사비 에르난데스 — 라이트닝 액셀 (초광속 번개 드리블 돌파)
        TigerDrive = 17,      // #8 로타어 마테우스 — 타이거 드라이브 (초장거리 캐논 슛)
        TenkuuOtoshi = 18,    // #10 펠레 — 천공 떨어뜨리기 (우주 별빛 궁극 슛)
        SnowAngel = 19,       // #3 파올로 말디니 — 스노우 엔젤 (얼음 클린 스틸)
        IronWall = 20,        // #5 프란츠 베켄바우어 — 아이언 월 (강철 방패 블록+전개)
        IgniteSteal = 21,     // #2 카푸 — 이그나이트 스틸 (화염 강탈+폭주 가속)
        GodHand = 22          // #1 레프 야신 — 갓 핸드 (거대 황금 손바닥 GK 선방)
    }

    public enum ImpactVfxType
    {
        BlazingFire = 0,     // 인페르노 불꽃
        NeonLaser = 1,       // 네온 레이저 빔
        CosmicPlasma = 2,    // 코즈믹 플라즈마
        GoldenLightning = 3, // 골든 썬더 번개
        EmeraldSonic = 4     // 에메랄드 소닉 블래스트
    }

    public enum SignatureCelebration
    {
        MbappeArmsCrossed = 0,   // 킬리안 음바페: 팔짱 끼기 크로스암
        DembeleSleep = 1,        // 우스만 뎀벨레: 나잇 나잇 수면 포즈
        Yamal304 = 2,            // 라민 야말: 304 핸드 사인 & 댄스
        BellinghamStand = 3,     // 주드 벨링엄: 양팔 수평 스탠드 포효
        PalmerCold = 4,          // 콜 파머: 콜드 추위 떨기
        PedriGlasses = 5,        // 페드리: 양손 안경 포즈
        KneeSlide = 6,           // 비티냐 / 말디니: 무릎 슬라이딩 포효
        BackflipJump = 7,        // 누누 멘데스: 공중 백플립 점프
        VanDijkChinStroke = 8,   // 버질 반 다이크: 턱 쓰다듬기 포즈
        HakimiPenguin = 9,       // 아슈라프 하키미: 펭귄 뒤뚱뒤뚱 댄스
        R9FingerWag = 10,        // 호나우두(R9): 검지 흔들기(핑거왜그)
        RonaldoSiu = 11,         // 크리스티아누 호날두: 호우(SIUUU) 점프 반회전
        MessiSkyPoint = 12,      // 리오넬 메시: 양손 하늘 가리키기
        MaradonaCameraRoar = 13, // 디에고 마라도나: 1994 카메라 돌진 포효
        PeleFistJump = 14,       // 펠레: 1970 오른주먹 공중 펀치 점프
        XaviKissBadge = 15,      // 사비 에르난데스: 엠블럼 키스 & 환호
        FistPumpRoar = 16,       // 마테우스 / 돈나룸마 / 야신: 어퍼컷 주먹 포효
        KaiserSalute = 17,       // 프란츠 베켄바우어: 카이저 황제 경례
        CafuSambaDance = 18,     // 카푸: 브라질 삼바 숄더 댄스
        SonCamera = 19           // 손흥민: 찰칵 세레머니
    }

    public enum PositionLine
    {
        Forward = 0,    // 공격수 (공격 스탯 최상, 수비 스탯 낮음)
        Midfielder = 1, // 미드필더 (패스·시야·볼배급 특화, 공수 밸런스)
        Defender = 2,   // 수비수 (수비·몸싸움 최상, 공격 결정력 낮음)
        Goalkeeper = 3  // 골키퍼 (선방 특화)
    }

    [Serializable]
    public struct FormationSlot
    {
        public string positionCode;   // 예: "ST", "LW", "RW", "CAM", "LCM", "RCM", "CDM", "LB", "LCB", "RCB", "RB"
        public PositionLine line;
        public float normDepthX;      // 인플레이 전술 기준 X 깊이 (-0.82 수비 ~ +0.42 최전방)
        public float normLaneZ;       // 인플레이 전술 기준 Z 좌우 폭 (-0.82 좌측면 ~ +0.82 우측면)
        public float kickoffDepthX;   // 킥오프 시 자기 진영 배치 X (-40m ~ -2m)
        public float kickoffLaneZ;    // 킥오프 시 좌우 배치 Z (-26m ~ +26m)

        public FormationSlot(string code, PositionLine posLine, float depthX, float laneZ, float koX, float koZ)
        {
            positionCode = code;
            line = posLine;
            normDepthX = depthX;
            normLaneZ = laneZ;
            kickoffDepthX = koX;
            kickoffLaneZ = koZ;
        }
    }

    [Serializable]
    public class FormationPreset
    {
        public string formationName;
        public string formationTitleKor;
        public string tacticalSummary;
        public FormationSlot[] outfieldSlots; // 10명 필드플레이어 슬롯 (0번 = 메인 스트라이커 1P 시작 포지션)
    }

    [Serializable]
    public class PlayerProfile
    {
        public string playerName;
        public string archetypeTag;
        public string positionCode = "ST";
        public PositionLine positionLine = PositionLine.Forward;
        public int jerseyNumber;
        public SignatureCelebration signatureCelebration = SignatureCelebration.BellinghamStand;
        public string celebrationNameKor = "양팔 수평 포효";
        public string customModelResourcePath;
        public string customTextureResourcePath;

        // 썬더일레븐 선수별 고유 필살기 (우리 팀 플레이어 전용 — AI 사용 불가)
        public PlayerHissatsuType signatureSkill = PlayerHissatsuType.None;
        public string skillNameKor = "";
        public HissatsuCategory skillCategory = HissatsuCategory.Shot;
        public Color skillThemeColor = new Color(1.0f, 0.82f, 0.22f);
        public float skillCooldownSeconds = 12f;

        public PlayerProfile WithSkill(
            PlayerHissatsuType skill,
            string nameKor,
            HissatsuCategory category,
            Color themeColor,
            float cooldownSeconds = 12f)
        {
            signatureSkill = skill;
            skillNameKor = nameKor;
            skillCategory = category;
            skillThemeColor = themeColor;
            skillCooldownSeconds = cooldownSeconds;
            return this;
        }

        // 신체 스펙
        public int heightCm;
        public int weightKg;
        public PreferredFoot preferredFoot;
        public int weakFootStars; // 1 ~ 5 (보통 2 ~ 4로 배정해 주발/약발 차이 체감)

        // 외형 랜덤 요소
        public HairStyleType hairStyle;
        public Color hairColor;
        public Color skinColor;
        public Color jerseyPrimaryColor;
        public Color jerseySecondaryColor;
        public Color shortsColor;
        public Color bootColor;

        // 핵심 능력치 (30 ~ 99) — 포지션별로 공격/미드/수비 특화 격차 부여!
        public int pace;        // 속력
        public int agility;     // 민첩성
        public int dribbling;   // 드리블 (터치 간격·드리블 민첩·개인기 정밀도)
        public int ballControl; // 볼 컨트롤 (퍼스트 터치 오차·급턴 밀착 제어)
        public int balance;     // 밸런스 (급턴 브레이크 손실 완화·경합 버팀)
        public int skillMoveStars; // 개인기 성급 (1 ~ 5성)
        public bool hasAcceleRateOverride;
        public AcceleRateType acceleRateOverride;
        public int finishing;   // 골 결정력 (공격수 높음 / 수비수 낮음)
        public int shotPower;   // 슛 파워
        public int longShots;   // 중거리 슛
        public int curve;       // 커브 (감아차기 핵심)
        public int acrobatics;  // 아크로바틱 (오버헤드킥/발리 핵심)
        public int passing;     // 패스/시야 (미드필더 최상)
        public int defense;     // 수비력/태클 (수비수 최상 / 공격수 낮음)
        public int physical;    // 몸싸움/피지컬
        public int reactions;   // 반응속도 (볼 터치/압박 반응)
        public int overall;     // 포지션 가중치 반영 종합 오버롤

        public int EffectivePace => pace > 0 ? Mathf.Clamp(pace, 30, 99) : 75;
        public int EffectiveAgility => agility > 0 ? Mathf.Clamp(agility, 30, 99) : 75;
        public int EffectivePhysical => physical > 0 ? Mathf.Clamp(physical, 30, 99) : 72;
        public int EffectiveDefense => defense > 0 ? Mathf.Clamp(defense, 30, 99) : 55;

        public int EffectiveDribbling => dribbling > 0
            ? dribbling
            : Mathf.Clamp(Mathf.RoundToInt(EffectiveAgility * 0.58f + EffectivePace * 0.20f + curve * 0.22f), 45, 99);

        public int EffectiveBallControl => ballControl > 0
            ? ballControl
            : Mathf.Clamp(Mathf.RoundToInt(EffectiveAgility * 0.46f + passing * 0.36f + finishing * 0.18f), 45, 99);

        public int EffectiveBalance => balance > 0
            ? balance
            : Mathf.Clamp(Mathf.RoundToInt(EffectiveAgility * 0.46f + EffectivePhysical * 0.32f + (PhysicalNimbleness - 0.80f) * 35f), 45, 99);

        public int EffectiveReactions => reactions > 0
            ? Mathf.Clamp(reactions, 30, 99)
            : Mathf.Clamp(Mathf.RoundToInt(EffectiveAgility * 0.45f + EffectiveBallControl * 0.40f + overall * 0.15f), 45, 99);

        public int EffectiveSkillMoveStars
        {
            get
            {
                if (skillMoveStars >= 1 && skillMoveStars <= 5)
                    return skillMoveStars;
                int drib = EffectiveDribbling;
                if (positionLine == PositionLine.Goalkeeper) return 1;
                if (drib >= 95 && EffectiveAgility >= 93) return 5;
                if (drib >= 89) return 4;
                if (drib >= 80) return 3;
                if (drib >= 68) return 2;
                return 1;
            }
        }

        public AcceleRateType EffectiveAcceleRate
        {
            get
            {
                if (hasAcceleRateOverride)
                    return acceleRateOverride;
                int safeHeight = heightCm > 0 ? heightCm : 178;
                int safeWeight = weightKg > 0 ? weightKg : 74;
                int safeAgility = EffectiveAgility;
                int safePhysical = EffectivePhysical;
                if (safeHeight <= 181 && safeWeight <= 74 && safeAgility >= 84 && (safeAgility - safePhysical >= 8 || safeHeight <= 175))
                    return AcceleRateType.Explosive;
                if (safeHeight >= 184 && safePhysical >= 80 && safeWeight >= 78 && (safePhysical - safeAgility >= 4 || safeHeight >= 190))
                    return AcceleRateType.Lengthy;
                return AcceleRateType.Controlled;
            }
        }

        public static int GetRequiredSkillStars(SkillMoveType move)
        {
            switch (move)
            {
                case SkillMoveType.None: return 0;
                case SkillMoveType.BallRoll: return 1;
                case SkillMoveType.Stepover:
                case SkillMoveType.BodyFeint: return 2;
                case SkillMoveType.MarseilleRoulette:
                case SkillMoveType.HeelToHeel:
                case SkillMoveType.DragBack: return 3;
                case SkillMoveType.LaCroqueta:
                case SkillMoveType.BerbatovSpin:
                case SkillMoveType.ScoopTurn: return 4;
                case SkillMoveType.Elastico: return 5;
                default: return 1;
            }
        }

        public bool CanPerformSkillMove(SkillMoveType move) => EffectiveSkillMoveStars >= GetRequiredSkillStars(move);

        public static SkillMoveType ClampSkillMoveToStars(SkillMoveType requested, int stars)
        {
            if (requested == SkillMoveType.None || stars <= 0)
                return SkillMoveType.None;

            int clampedStars = Mathf.Clamp(stars, 1, 5);
            if (clampedStars >= GetRequiredSkillStars(requested))
                return requested;

            switch (requested)
            {
                case SkillMoveType.Elastico:
                    if (clampedStars >= 4) return SkillMoveType.LaCroqueta;
                    if (clampedStars >= 2) return SkillMoveType.BodyFeint;
                    return SkillMoveType.BallRoll;

                case SkillMoveType.LaCroqueta:
                    return clampedStars >= 2 ? SkillMoveType.BodyFeint : SkillMoveType.BallRoll;

                case SkillMoveType.BerbatovSpin:
                    if (clampedStars >= 3) return SkillMoveType.MarseilleRoulette;
                    return clampedStars >= 2 ? SkillMoveType.Stepover : SkillMoveType.BallRoll;

                case SkillMoveType.ScoopTurn:
                    if (clampedStars >= 3) return SkillMoveType.DragBack;
                    return clampedStars >= 2 ? SkillMoveType.BodyFeint : SkillMoveType.BallRoll;

                case SkillMoveType.MarseilleRoulette:
                case SkillMoveType.HeelToHeel:
                    return clampedStars >= 2 ? SkillMoveType.Stepover : SkillMoveType.BallRoll;

                case SkillMoveType.DragBack:
                    return clampedStars >= 2 ? SkillMoveType.BodyFeint : SkillMoveType.BallRoll;

                case SkillMoveType.Stepover:
                case SkillMoveType.BodyFeint:
                    return SkillMoveType.BallRoll;

                default:
                    return SkillMoveType.BallRoll;
            }
        }

        public float EvaluateAcceleRateMultiplier(float sprintElapsedSeconds)
        {
            float t = float.IsFinite(sprintElapsedSeconds) ? Mathf.Max(0f, sprintElapsedSeconds) : 0f;
            switch (EffectiveAcceleRate)
            {
                case AcceleRateType.Explosive:
                    if (t <= 0.60f) return 1.32f;
                    return Mathf.Lerp(1.32f, 0.94f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.60f, 1.15f, t)));

                case AcceleRateType.Lengthy:
                    if (t <= 0.48f) return 0.72f;
                    if (t <= 0.90f)
                        return Mathf.Lerp(0.72f, 1.10f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.48f, 0.90f, t)));
                    return Mathf.Lerp(1.10f, 1.24f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.90f, 1.35f, t)));

                default:
                    return 1.00f;
            }
        }

        public float ComputeTurnSpeedRetention01(float turnAngleDeg, bool isSprinting, bool isTechnical)
        {
            if (!float.IsFinite(turnAngleDeg))
                return 1f;

            float angle = Mathf.Clamp(Mathf.Abs(turnAngleDeg), 0f, 180f);
            if (angle <= 18f)
                return 1f;

            float turnRatio = Mathf.InverseLerp(18f, 180f, angle);
            float agiNorm = Mathf.InverseLerp(45f, 99f, EffectiveAgility);
            float balNorm = Mathf.InverseLerp(45f, 99f, EffectiveBalance);
            float dribNorm = Mathf.InverseLerp(45f, 99f, EffectiveDribbling);
            float controlScore = agiNorm * 0.42f + balNorm * 0.33f + dribNorm * 0.25f;
            float nimbleNorm = Mathf.Clamp01(Mathf.InverseLerp(0.80f, 1.22f, PhysicalNimbleness));
            float combined = controlScore * 0.80f + nimbleNorm * 0.20f;

            float minRetention;
            if (isTechnical)
                minRetention = Mathf.Lerp(0.56f, 0.82f, combined);
            else if (isSprinting)
                minRetention = Mathf.Lerp(0.24f, 0.46f, combined);
            else
                minRetention = Mathf.Lerp(0.38f, 0.64f, combined);

            float curve = isSprinting && !isTechnical ? Mathf.Pow(turnRatio, 1.15f) : turnRatio;
            float retention = Mathf.Lerp(1.0f, minRetention, curve);
            return float.IsFinite(retention) ? Mathf.Clamp(retention, 0.20f, 1.0f) : 0.60f;
        }

        public float ComputeDribbleTouchCompressionFactor()
        {
            float dribNorm = Mathf.InverseLerp(50f, 99f, EffectiveDribbling);
            float ctrlNorm = Mathf.InverseLerp(50f, 99f, EffectiveBallControl);
            float reactNorm = Mathf.InverseLerp(50f, 99f, EffectiveReactions);
            float mastery01 = Mathf.Clamp01(dribNorm * 0.45f + ctrlNorm * 0.35f + reactNorm * 0.20f);
            float factor = Mathf.Lerp(1.00f, 0.78f, mastery01);
            return float.IsFinite(factor) ? Mathf.Clamp(factor, 0.78f, 1.00f) : 0.90f;
        }

        public PlayerProfile WithDribbleProfile(int drib, int ctrl, int bal, int stars = 0, AcceleRateType? acceleRate = null)
        {
            dribbling = Mathf.Clamp(drib, 35, 99);
            ballControl = Mathf.Clamp(ctrl, 35, 99);
            balance = Mathf.Clamp(bal, 35, 99);
            if (stars >= 1 && stars <= 5)
                skillMoveStars = stars;
            if (acceleRate.HasValue)
            {
                hasAcceleRateOverride = true;
                acceleRateOverride = acceleRate.Value;
            }
            return this;
        }

        public PlayerProfile WithCustomModel(string modelResourcePath, string textureResourcePath = null)
        {
            customModelResourcePath = modelResourcePath;
            customTextureResourcePath = textureResourcePath;
            return this;
        }

        public int AttackRating => Mathf.RoundToInt(finishing * 0.42f + shotPower * 0.22f + acrobatics * 0.18f + curve * 0.18f);
        public int DefenseRating => Mathf.RoundToInt(defense * 0.65f + physical * 0.35f);

        // 신체 조건(키·몸무게)에 따른 체감 보정 계수
        public float HeightScale => (heightCm > 0 ? heightCm : 178) / 180f;

        public float Bmi
        {
            get
            {
                float safeHeight = heightCm > 0 ? heightCm : 178f;
                float safeWeight = weightKg > 0 ? weightKg : 74f;
                float hm = safeHeight * 0.01f;
                float bmi = safeWeight / Mathf.Max(0.01f, hm * hm);
                return float.IsFinite(bmi) ? bmi : 23.35f;
            }
        }

        /// <summary>
        /// 체중/BMI 기반 가로 체형 두께 배율 (마른 선수 ~0.86, 근육질/거구 ~1.18)
        /// </summary>
        public float BodyBuildScale
        {
            get
            {
                float scale = Mathf.Clamp(0.84f + (Bmi - 19.5f) * 0.042f, 0.84f, 1.20f);
                return float.IsFinite(scale) ? scale : 1.00f;
            }
        }

        /// <summary>
        /// 키가 작고 가벼울수록 폭발적 가속 & 방향전환 민첩성 상승 (1.18x), 크고 무거울수록 묵직함 (0.82x)
        /// </summary>
        public float PhysicalNimbleness
        {
            get
            {
                float safeHeight = heightCm > 0 ? heightCm : 178f;
                float safeWeight = weightKg > 0 ? weightKg : 74f;
                float heightNorm = Mathf.InverseLerp(202f, 163f, safeHeight); // 작을수록 1에 가까움
                float weightNorm = Mathf.InverseLerp(98f, 56f, safeWeight);   // 가벼울수록 1에 가까움
                float result = Mathf.Lerp(0.80f, 1.22f, heightNorm * 0.55f + weightNorm * 0.45f);
                return float.IsFinite(result) ? result : 1.01f;
            }
        }

        /// <summary>
        /// 실제 인게임 무볼 스프린트 최고 이동 속도 (m/s) - 105m 경기장 기준 6.8 ~ 9.6 m/s 스케일!
        /// </summary>
        public float EffectiveTopSpeed
        {
            get
            {
                float safePace = pace > 0 ? pace : 75f;
                float safeWeight = weightKg > 0 ? weightKg : 74f;
                float paceNorm = Mathf.InverseLerp(50f, 99f, safePace);
                float curvedPace = Mathf.Lerp(paceNorm, paceNorm * paceNorm, 0.40f);
                float statSpeed = Mathf.Lerp(6.85f, 9.50f, curvedPace);
                float lightBonus = Mathf.Lerp(-0.10f, 0.12f, Mathf.InverseLerp(98f, 58f, safeWeight));
                float result = Mathf.Clamp(statSpeed + lightBonus, 6.80f, 9.60f);
                return float.IsFinite(result) ? result : 7.80f;
            }
        }

        /// <summary>
        /// 가속력 (10 ~ 20 m/s² 기준 + 체형/민첩성 반영)
        /// </summary>
        public float EffectiveAcceleration
        {
            get
            {
                float agilityNorm = Mathf.InverseLerp(45f, 99f, EffectiveAgility);
                float paceNorm = Mathf.InverseLerp(45f, 99f, EffectivePace);
                float baseAccel = Mathf.Lerp(10.0f, 19.5f, agilityNorm * 0.62f + paceNorm * 0.38f);
                float result = baseAccel * PhysicalNimbleness;
                return float.IsFinite(result) ? result : 14.5f;
            }
        }

        /// <summary>
        /// 회전/방향전환 반응 속도 (체형 및 민첩성 반영)
        /// </summary>
        public float EffectiveTurnSpeed
        {
            get
            {
                float baseTurn = Mathf.Lerp(6.2f, 14.8f, Mathf.InverseLerp(45f, 99f, EffectiveAgility));
                float result = baseTurn * PhysicalNimbleness;
                return float.IsFinite(result) ? result : 10.5f;
            }
        }

        /// <summary>
        /// 키가 클수록 공중볼(오버헤드킥/발리) 타점 도달 범위 보너스
        /// </summary>
        public float AerialReachBonus
        {
            get
            {
                float safeHeight = heightCm > 0 ? heightCm : 178f;
                float result = Mathf.Lerp(-0.10f, 0.38f, Mathf.InverseLerp(165f, 202f, safeHeight));
                return float.IsFinite(result) ? result : 0.068f;
            }
        }

        /// <summary>
        /// 체격이 클수록 슛 임팩트 시 실리는 체중 파워 보너스
        /// </summary>
        public float HeavyShotBonus
        {
            get
            {
                float safeWeight = weightKg > 0 ? weightKg : 74f;
                float result = Mathf.Lerp(-0.03f, 0.09f, Mathf.InverseLerp(58f, 96f, safeWeight));
                return float.IsFinite(result) ? result : 0.02f;
            }
        }

        public string PreferredFootKorean => preferredFoot == PreferredFoot.Right ? "오른발" : "왼발";

        public int LeftFootRating => preferredFoot == PreferredFoot.Left ? 5 : Mathf.Clamp(weakFootStars, 1, 5);
        public int RightFootRating => preferredFoot == PreferredFoot.Right ? 5 : Mathf.Clamp(weakFootStars, 1, 5);

        public string FifaFootSummary
        {
            get
            {
                string tag = weakFootStars >= 5 ? "양발" : PreferredFootKorean;
                return $"{tag} (왼 {LeftFootRating} - 오 {RightFootRating})";
            }
        }

        public string HairStyleKorean
        {
            get
            {
                switch (hairStyle)
                {
                    case HairStyleType.ShortCrop: return "클래식 숏컷";
                    case HairStyleType.SpikyCrest: return "스파이키 크레스트";
                    case HairStyleType.BigAfro: return "빅 아프로";
                    case HairStyleType.TopKnotPonytail: return "탑노트 포니테일";
                    case HairStyleType.LongDreads: return "장발 드레드";
                    case HairStyleType.Mohawk: return "와일드 모히칸";
                    case HairStyleType.SidePart: return "가르마 투블럭";
                    case HairStyleType.HeadbandLong: return "헤어밴드 장발";
                    default: return "커스텀 헤어";
                }
            }
        }

        public string BodyFeelSummary
        {
            get
            {
                if (heightCm <= 173 && weightKg <= 68)
                    return "초경량 테크니션 → 폭발적 가속 · 칼같은 방향전환 · 잔발 드리블 최상";
                if (heightCm <= 178 && weightKg <= 73)
                    return "날렵한 밸런스형 → 빠릿빠릿한 체감 · 민첩한 퍼스트터치";
                if (heightCm >= 190 && weightKg >= 86)
                    return "장신 헤비급 전차 → 묵직한 방향전환 · 대포알 슛파워 · 높은 오버헤드 타점";
                if (heightCm >= 187)
                    return "장신 타겟형 → 넓은 공중볼 타점 · 시원한 보폭 · 강한 몸싸움";
                if (weightKg >= 84)
                    return "단단한 근육질 → 강력한 슛 임팩트 · 몸싸움 우위 · 다소 묵직한 선회";
                return "표준 올라운더 체형 → 공수 밸런스와 안정적인 슈팅 밸런스";
            }
        }

        public string PositionSpecialtySummary
        {
            get
            {
                return positionLine switch
                {
                    PositionLine.Forward => "🔥 공격 특화 (결정력·슈팅 최상 / 수비력 낮음)",
                    PositionLine.Midfielder => "🎯 중원 특화 (패스·시야·볼배급 최상 / 공수 밸런스)",
                    PositionLine.Defender => "🛡️ 수비 특화 (태클·몸싸움 최상 / 공격력 낮음)",
                    _ => "🧤 골키퍼 특화 (슈퍼 세이브·반사신경·공중볼 장악 최상)"
                };
            }
        }
    }

    public static class PlayerProfileGenerator
    {
        private static readonly string[] FamousGoalkeeperNames =
        {
            "조현우 (Jo Hyeon-woo)", "알리송 베케르 (Alisson)", "티보 쿠르투아 (Courtois)",
            "마누엘 노이어 (Neuer)", "잔루이지 부폰 (Buffon)", "이케르 카시야스 (Casillas)",
            "이운재 (Lee Woon-jae)", "에데르송 (Ederson)", "얀 오블락 (Oblak)",
            "다비드 데 헤아 (De Gea)", "에밀리아노 마르티네스 (Dibu)", "잔루이지 돈나룸마 (Donnarumma)",
            "페트르 체흐 (Čech)", "올리버 칸 (Kahn)", "에드윈 판 데르 사르 (Van der Sar)"
        };

        private static readonly string[] FamousManagerNames =
        {
            "거스 히딩크 (Guus Hiddink)", "펩 과르디올라 (Pep Guardiola)", "위르겐 클롭 (Jürgen Klopp)",
            "카를로 안첼로티 (Carlo Ancelotti)", "알렉스 퍼거슨 (Sir Alex Ferguson)", "조세 무리뉴 (José Mourinho)",
            "파울루 벤투 (Paulo Bento)", "아르센 벵거 (Arsène Wenger)", "지네딘 지단 (Zinedine Zidane)",
            "루이스 엔리케 (Luis Enrique)", "토마스 투헬 (Thomas Tuchel)", "디에고 시메오네 (Diego Simeone)"
        };

        public static string PickRandomManagerName(string exclude = null)
        {
            string picked = FamousManagerNames[UnityEngine.Random.Range(0, FamousManagerNames.Length)];
            int guard = 0;
            while (!string.IsNullOrEmpty(exclude) && picked == exclude && guard++ < 20)
            {
                picked = FamousManagerNames[UnityEngine.Random.Range(0, FamousManagerNames.Length)];
            }
            return picked;
        }
        private static readonly string[] FamousNames =
        {
            "손흥민 (Son)", "크리스티아누 호날두 (Ronaldo)", "리오넬 메시 (Messi)",
            "킬리안 음바페 (Mbappé)", "엘링 홀란 (Haaland)", "즐라탄 이브라히모비치 (Zlatan)",
            "호나우지뉴 (Ronaldinho)", "비니시우스 Jr. (Vinícius)", "네이마르 Jr. (Neymar)",
            "웨인 루니 (Rooney)", "가레스 베일 (Bale)", "모하메드 살라 (Salah)",
            "라민 야말 (Yamal)", "티에리 앙리 (Henry)", "디디에 드록바 (Drogba)",
            "로베르트 레반도프스키 (Lewandowski)", "루이스 수아레스 (Suárez)", "카림 벤제마 (Benzema)",
            "앙투안 그리즈만 (Griezmann)", "해리 케인 (Kane)", "호나우두 (R9)", "사뮈엘 에투 (Eto'o)"
        };

        private static readonly string[] FamousMidfielderNames =
        {
            "케빈 더 브라위너 (De Bruyne)", "주드 벨링엄 (Bellingham)", "이강인 (Lee Kang-in)",
            "박지성 (Park Ji-sung)", "데이비드 베컴 (Beckham)", "루카 모드리치 (Modrić)",
            "지네딘 지단 (Zidane)", "안드레스 이니에스타 (Iniesta)", "토니 크로스 (Kroos)",
            "로드리 (Rodri)", "페데리코 발베르데 (Valverde)", "자말 무시알라 (Musiala)",
            "플로리안 비르츠 (Wirtz)", "페드리 (Pedri)", "마르틴 외데고르 (Ødegaard)",
            "안드레아 피를로 (Pirlo)", "은골로 캉테 (Kanté)", "카세미루 (Casemiro)"
        };

        private static readonly string[] FamousDefenderNames =
        {
            "김민재 (Kim Min-jae)", "버질 반 다이크 (Van Dijk)", "세르히오 라모스 (Ramos)",
            "파올로 말디니 (Maldini)", "안토니오 뤼디거 (Rüdiger)", "후벵 디아스 (Rúben Dias)",
            "윌리엄 살리바 (Saliba)", "요슈코 그바르디올 (Gvardiol)", "알폰소 데이비스 (Davies)",
            "아슈라프 하키미 (Hakimi)", "카를레스 푸욜 (Puyol)", "알레산드로 네스타 (Nesta)",
            "마르키뉴스 (Marquinhos)", "테오 에르난데스 (Theo)", "트렌트 알렉산더-아놀드 (Arnold)",
            "홍명보 (Hong Myung-bo)", "히카르두 카르발류 (Carvalho)", "존 테리 (Terry)"
        };

        private static readonly FormationPreset[] AllFormations =
        {
            new FormationPreset
            {
                formationName = "3-4-3",
                formationTitleKor = "3-4-3 플랫 (정통 스리톱 & 4미드)",
                tacticalSummary = "전방 스리톱과 좌우 윙 미드필더의 클래식 3-4-3 공격 밸런스",
                outfieldSlots = new[]
                {
                    new FormationSlot("ST",  PositionLine.Forward,    +0.38f,  0.00f, -2.2f,   0.0f),
                    new FormationSlot("LW",  PositionLine.Forward,    +0.28f, -0.66f, -6.5f, -19.5f),
                    new FormationSlot("RW",  PositionLine.Forward,    +0.28f, +0.66f, -6.5f, +19.5f),
                    new FormationSlot("LM",  PositionLine.Midfielder, -0.02f, -0.68f, -14.0f, -21.0f),
                    new FormationSlot("LCM", PositionLine.Midfielder, -0.10f, -0.24f, -17.0f,  -7.5f),
                    new FormationSlot("RCM", PositionLine.Midfielder, -0.10f, +0.24f, -17.0f,  +7.5f),
                    new FormationSlot("RM",  PositionLine.Midfielder, -0.02f, +0.68f, -14.0f, +21.0f),
                    new FormationSlot("LCB", PositionLine.Defender,   -0.62f, -0.50f, -34.0f, -15.5f),
                    new FormationSlot("CB",  PositionLine.Defender,   -0.68f,  0.00f, -36.5f,   0.0f),
                    new FormationSlot("RCB", PositionLine.Defender,   -0.62f, +0.50f, -34.0f, +15.5f)
                }
            },
            new FormationPreset
            {
                formationName = "3-4-3D",
                formationTitleKor = "3-4-3 다이아몬드 (크루이프 토털풋볼)",
                tacticalSummary = "공격형 MF(CAM)와 수비형 MF(CDM) 중심의 다이아몬드 중원 지배",
                outfieldSlots = new[]
                {
                    new FormationSlot("ST",  PositionLine.Forward,    +0.40f,  0.00f, -2.2f,   0.0f),
                    new FormationSlot("LW",  PositionLine.Forward,    +0.30f, -0.68f, -6.0f, -20.5f),
                    new FormationSlot("RW",  PositionLine.Forward,    +0.30f, +0.68f, -6.0f, +20.5f),
                    new FormationSlot("CAM", PositionLine.Midfielder, +0.12f,  0.00f, -11.0f,   0.0f),
                    new FormationSlot("LCM", PositionLine.Midfielder, -0.06f, -0.46f, -16.0f, -14.0f),
                    new FormationSlot("RCM", PositionLine.Midfielder, -0.06f, +0.46f, -16.0f, +14.0f),
                    new FormationSlot("CDM", PositionLine.Midfielder, -0.24f,  0.00f, -21.5f,   0.0f),
                    new FormationSlot("LCB", PositionLine.Defender,   -0.62f, -0.48f, -34.0f, -15.0f),
                    new FormationSlot("CB",  PositionLine.Defender,   -0.68f,  0.00f, -36.5f,   0.0f),
                    new FormationSlot("RCB", PositionLine.Defender,   -0.62f, +0.48f, -34.0f, +15.0f)
                }
            },
            new FormationPreset
            {
                formationName = "3-2-2-3",
                formationTitleKor = "3-2-2-3 박스 미드필드 (펩 과르디올라 W-M)",
                tacticalSummary = "더블 공격형 MF와 더블 수비형 MF의 4각 박스 중원 점유 전술",
                outfieldSlots = new[]
                {
                    new FormationSlot("ST",  PositionLine.Forward,    +0.40f,  0.00f, -2.2f,   0.0f),
                    new FormationSlot("LW",  PositionLine.Forward,    +0.30f, -0.72f, -6.0f, -22.0f),
                    new FormationSlot("RW",  PositionLine.Forward,    +0.30f, +0.72f, -6.0f, +22.0f),
                    new FormationSlot("LAM", PositionLine.Midfielder, +0.08f, -0.32f, -12.0f,  -9.5f),
                    new FormationSlot("RAM", PositionLine.Midfielder, +0.08f, +0.32f, -12.0f,  +9.5f),
                    new FormationSlot("LDM", PositionLine.Midfielder, -0.20f, -0.28f, -20.5f,  -8.5f),
                    new FormationSlot("RDM", PositionLine.Midfielder, -0.20f, +0.28f, -20.5f,  +8.5f),
                    new FormationSlot("LCB", PositionLine.Defender,   -0.62f, -0.48f, -34.0f, -15.0f),
                    new FormationSlot("CB",  PositionLine.Defender,   -0.68f,  0.00f, -36.5f,   0.0f),
                    new FormationSlot("RCB", PositionLine.Defender,   -0.62f, +0.48f, -34.0f, +15.0f)
                }
            },
            new FormationPreset
            {
                formationName = "3-4-2-1",
                formationTitleKor = "3-4-2-1 섀도우 투톱 (중앙 집중 돌파)",
                tacticalSummary = "최전방 원톱 뒤 두 명의 섀도우 공격수와 좌우 측면 미드필더의 하프스페이스 공략",
                outfieldSlots = new[]
                {
                    new FormationSlot("ST",  PositionLine.Forward,    +0.40f,  0.00f, -2.2f,   0.0f),
                    new FormationSlot("LF",  PositionLine.Forward,    +0.22f, -0.34f, -8.0f, -10.5f),
                    new FormationSlot("RF",  PositionLine.Forward,    +0.22f, +0.34f, -8.0f, +10.5f),
                    new FormationSlot("LM",  PositionLine.Midfielder, -0.04f, -0.74f, -14.5f, -22.5f),
                    new FormationSlot("LCM", PositionLine.Midfielder, -0.14f, -0.24f, -18.0f,  -7.2f),
                    new FormationSlot("RCM", PositionLine.Midfielder, -0.14f, +0.24f, -18.0f,  +7.2f),
                    new FormationSlot("RM",  PositionLine.Midfielder, -0.04f, +0.74f, -14.5f, +22.5f),
                    new FormationSlot("LCB", PositionLine.Defender,   -0.62f, -0.48f, -34.0f, -15.0f),
                    new FormationSlot("CB",  PositionLine.Defender,   -0.68f,  0.00f, -36.5f,   0.0f),
                    new FormationSlot("RCB", PositionLine.Defender,   -0.62f, +0.48f, -34.0f, +15.0f)
                }
            },
            new FormationPreset
            {
                formationName = "3-1-3-3",
                formationTitleKor = "3-1-3-3 하이프레싱 (초공격 전방 압박)",
                tacticalSummary = "원볼란치(CDM) 위 3명의 공격형 중원과 스리톱의 파상 공세",
                outfieldSlots = new[]
                {
                    new FormationSlot("ST",  PositionLine.Forward,    +0.42f,  0.00f, -2.2f,   0.0f),
                    new FormationSlot("LW",  PositionLine.Forward,    +0.34f, -0.64f, -5.5f, -19.0f),
                    new FormationSlot("RW",  PositionLine.Forward,    +0.34f, +0.64f, -5.5f, +19.0f),
                    new FormationSlot("LM",  PositionLine.Midfielder, +0.06f, -0.62f, -12.5f, -19.0f),
                    new FormationSlot("CAM", PositionLine.Midfielder, +0.08f,  0.00f, -12.0f,   0.0f),
                    new FormationSlot("RM",  PositionLine.Midfielder, +0.06f, +0.62f, -12.5f, +19.0f),
                    new FormationSlot("CDM", PositionLine.Midfielder, -0.22f,  0.00f, -21.0f,   0.0f),
                    new FormationSlot("LCB", PositionLine.Defender,   -0.58f, -0.46f, -33.0f, -14.5f),
                    new FormationSlot("CB",  PositionLine.Defender,   -0.64f,  0.00f, -35.5f,   0.0f),
                    new FormationSlot("RCB", PositionLine.Defender,   -0.58f, +0.46f, -33.0f, +14.5f)
                }
            },
            new FormationPreset
            {
                formationName = "3-3-1-3",
                formationTitleKor = "3-3-1-3 콤팩트 역습 (탄탄한 중원)",
                tacticalSummary = "3인 중앙 미드필더 블록과 자유로운 10번(CAM)의 카운터 어택",
                outfieldSlots = new[]
                {
                    new FormationSlot("ST",  PositionLine.Forward,    +0.38f,  0.00f, -2.2f,   0.0f),
                    new FormationSlot("LW",  PositionLine.Forward,    +0.26f, -0.58f, -7.0f, -17.5f),
                    new FormationSlot("RW",  PositionLine.Forward,    +0.26f, +0.58f, -7.0f, +17.5f),
                    new FormationSlot("CAM", PositionLine.Midfielder, +0.10f,  0.00f, -11.5f,   0.0f),
                    new FormationSlot("LM",  PositionLine.Midfielder, -0.12f, -0.56f, -17.5f, -17.0f),
                    new FormationSlot("CM",  PositionLine.Midfielder, -0.18f,  0.00f, -19.5f,   0.0f),
                    new FormationSlot("RM",  PositionLine.Midfielder, -0.12f, +0.56f, -17.5f, +17.0f),
                    new FormationSlot("LCB", PositionLine.Defender,   -0.64f, -0.52f, -34.5f, -16.0f),
                    new FormationSlot("CB",  PositionLine.Defender,   -0.70f,  0.00f, -37.0f,   0.0f),
                    new FormationSlot("RCB", PositionLine.Defender,   -0.64f, +0.52f, -34.5f, +16.0f)
                }
            }
        };

        public static int FormationCount => AllFormations.Length;

        public static FormationPreset GetFormationByIndex(int index)
        {
            if (AllFormations.Length == 0) return GetCurrentBestXIFormation();
            int safe = ((index % AllFormations.Length) + AllFormations.Length) % AllFormations.Length;
            return AllFormations[safe];
        }

        public static FormationPreset PickRandomFormation(string excludeName = null)
        {
            if (AllFormations.Length == 0) return GetCurrentBestXIFormation();
            int idx = UnityEngine.Random.Range(0, AllFormations.Length);
            if (!string.IsNullOrEmpty(excludeName) && AllFormations.Length > 1 && AllFormations[idx].formationName == excludeName)
                idx = (idx + 1 + UnityEngine.Random.Range(0, AllFormations.Length - 1)) % AllFormations.Length;
            return AllFormations[idx];
        }

        public static FormationPreset GetCurrentBestXIFormation()
        {
            return new FormationPreset
            {
                formationName = "3-4-3",
                formationTitleKor = "2025 FIFPRO 월드 베스트 11 (3-4-3)",
                tacticalSummary = "음바페·뎀벨레·야말 최강 스리톱과 벨링엄·페드리·비티냐·파머 초호화 중원",
                outfieldSlots = new[]
                {
                    new FormationSlot("ST",  PositionLine.Forward,    +0.38f,  0.00f, -2.2f,   0.0f),
                    new FormationSlot("LW",  PositionLine.Forward,    +0.28f, -0.66f, -6.5f, -19.0f),
                    new FormationSlot("RW",  PositionLine.Forward,    +0.28f, +0.66f, -6.5f, +19.0f),
                    new FormationSlot("LM",  PositionLine.Midfielder, -0.05f, -0.68f, -15.0f, -21.0f),
                    new FormationSlot("LCM", PositionLine.Midfielder, -0.14f, -0.24f, -17.5f,  -7.5f),
                    new FormationSlot("RCM", PositionLine.Midfielder, -0.14f, +0.24f, -17.5f,  +7.5f),
                    new FormationSlot("RM",  PositionLine.Midfielder, -0.05f, +0.68f, -15.0f, +21.0f),
                    new FormationSlot("LCB", PositionLine.Defender,   -0.64f, -0.48f, -34.0f, -15.0f),
                    new FormationSlot("CB",  PositionLine.Defender,   -0.68f,  0.00f, -36.5f,   0.0f),
                    new FormationSlot("RCB", PositionLine.Defender,   -0.64f, +0.48f, -34.0f, +15.0f)
                }
            };
        }

        public static FormationPreset GetLegendsBestXIFormation()
        {
            return new FormationPreset
            {
                formationName = "3-4-3",
                formationTitleKor = "발롱도르 드림팀 역대 베스트 11 (3-4-3)",
                tacticalSummary = "호나우두·호날두·메시 전설 스리톱과 마라도나·펠레·사비·마테우스 신화 중원",
                outfieldSlots = new[]
                {
                    new FormationSlot("ST",  PositionLine.Forward,    +0.38f,  0.00f, -2.2f,   0.0f),
                    new FormationSlot("LW",  PositionLine.Forward,    +0.28f, -0.66f, -6.5f, -19.0f),
                    new FormationSlot("RW",  PositionLine.Forward,    +0.28f, +0.66f, -6.5f, +19.0f),
                    new FormationSlot("LM",  PositionLine.Midfielder, -0.05f, -0.68f, -15.0f, -21.0f),
                    new FormationSlot("LCM", PositionLine.Midfielder, -0.14f, -0.24f, -17.5f,  -7.5f),
                    new FormationSlot("RCM", PositionLine.Midfielder, -0.14f, +0.24f, -17.5f,  +7.5f),
                    new FormationSlot("RM",  PositionLine.Midfielder, -0.05f, +0.68f, -15.0f, +21.0f),
                    new FormationSlot("LCB", PositionLine.Defender,   -0.64f, -0.48f, -34.0f, -15.0f),
                    new FormationSlot("CB",  PositionLine.Defender,   -0.68f,  0.00f, -36.5f,   0.0f),
                    new FormationSlot("RCB", PositionLine.Defender,   -0.64f, +0.48f, -34.0f, +15.0f)
                }
            };
        }

        private static PlayerProfile BuildFixedPlayer(
            string name, string tag, string posCode, PositionLine line, int number,
            int heightCm, int weightKg, PreferredFoot foot, int weakFoot,
            HairStyleType hair, Color hairCol, Color skinCol,
            Color jerseyPrimary, Color jerseySecondary, Color shortsCol, Color bootCol,
            int pace, int agility, int finishing, int shotPower, int longShots, int curve, int acrobatics, int passing, int defense, int physical, int overall,
            SignatureCelebration celeb, string celebNameKor)
        {
            return new PlayerProfile
            {
                playerName = name,
                archetypeTag = tag,
                positionCode = posCode,
                positionLine = line,
                jerseyNumber = number,
                heightCm = heightCm,
                weightKg = weightKg,
                preferredFoot = foot,
                weakFootStars = weakFoot,
                hairStyle = hair,
                hairColor = hairCol,
                skinColor = skinCol,
                jerseyPrimaryColor = jerseyPrimary,
                jerseySecondaryColor = jerseySecondary,
                shortsColor = shortsCol,
                bootColor = bootCol,
                pace = pace,
                agility = agility,
                finishing = finishing,
                shotPower = shotPower,
                longShots = longShots,
                curve = curve,
                acrobatics = acrobatics,
                passing = passing,
                defense = defense,
                physical = physical,
                overall = overall,
                signatureCelebration = celeb,
                celebrationNameKor = celebNameKor
            };
        }

        public static PlayerProfile GetCurrentBestXIGoalkeeper()
        {
            return BuildFixedPlayer(
                "잔루이지 돈나룸마 (Donnarumma)", "2025 FIFPRO 월드 베스트 GK", "GK", PositionLine.Goalkeeper, 99,
                196, 90, PreferredFoot.Right, 3,
                HairStyleType.ShortCrop, new Color(0.14f, 0.11f, 0.09f), new Color(0.94f, 0.78f, 0.66f),
                new Color(0.12f, 0.82f, 0.44f), new Color(0.06f, 0.12f, 0.10f), new Color(0.08f, 0.12f, 0.14f), new Color(0.98f, 0.86f, 0.18f),
                72, 86, 38, 86, 44, 52, 92, 82, 93, 91, 91,
                SignatureCelebration.FistPumpRoar, "양팔 어퍼컷 포효")
                .WithSkill(PlayerHissatsuType.MajinTheHand, "마신 더 핸드", HissatsuCategory.Goalkeeper, new Color(1.0f, 0.78f, 0.14f), 14f);
        }

        public static PlayerProfile GetLegendsBestXIGoalkeeper()
        {
            return BuildFixedPlayer(
                "레프 야신 (Lev Yashin)", "발롱도르 유일 GK · 검은 거미", "GK", PositionLine.Goalkeeper, 1,
                189, 82, PreferredFoot.Right, 3,
                HairStyleType.SidePart, new Color(0.12f, 0.10f, 0.09f), new Color(0.95f, 0.80f, 0.69f),
                new Color(0.10f, 0.10f, 0.12f), new Color(0.94f, 0.78f, 0.22f), new Color(0.08f, 0.08f, 0.10f), new Color(0.12f, 0.12f, 0.14f),
                74, 92, 40, 88, 45, 55, 96, 84, 97, 90, 95,
                SignatureCelebration.FistPumpRoar, "검은 거미 포효")
                .WithCustomModel("Models/Yashin/YashinRigged", null)
                .WithSkill(PlayerHissatsuType.GodHand, "갓 핸드", HissatsuCategory.Goalkeeper, new Color(1.0f, 0.86f, 0.20f), 14f);
        }

        public static PlayerProfile[] GetCurrentBestXIOutfield()
        {
            Color blueMain = new Color(0.10f, 0.40f, 0.94f);
            Color blueTrim = new Color(0.94f, 0.97f, 1.0f);
            Color blueShorts = new Color(0.07f, 0.16f, 0.36f);

            Color skinLight = new Color(0.95f, 0.79f, 0.68f);
            Color skinTan = new Color(0.84f, 0.63f, 0.46f);
            Color skinBrown = new Color(0.56f, 0.38f, 0.26f);
            Color skinDark = new Color(0.36f, 0.23f, 0.16f);

            Color hairBlack = new Color(0.08f, 0.07f, 0.07f);
            Color hairDarkBrown = new Color(0.22f, 0.14f, 0.09f);
            Color hairBrown = new Color(0.38f, 0.24f, 0.14f);

            return new[]
            {
                // 0: ST — 킬리안 음바페 #9
                BuildFixedPlayer(
                    "킬리안 음바페 (Mbappé)", "초음속 스트라이커 · 2025 월드 XI", "ST", PositionLine.Forward, 9,
                    178, 75, PreferredFoot.Right, 4,
                    HairStyleType.ShortCrop, hairBlack, skinBrown,
                    blueMain, blueTrim, blueShorts, new Color(0.98f, 0.25f, 0.45f),
                    98, 95, 94, 93, 87, 86, 91, 84, 42, 82, 94,
                    SignatureCelebration.MbappeArmsCrossed, "팔짱 끼기 크로스암")
                    .WithDribbleProfile(95, 93, 85, 5, AcceleRateType.Controlled)
                    .WithSkill(PlayerHissatsuType.WolfLegend, "울프 레전드", HissatsuCategory.Shot, new Color(0.26f, 0.86f, 1.0f), 13f),

                // 1: LW — 우스만 뎀벨레 #10
                BuildFixedPlayer(
                    "우스만 뎀벨레 (Dembélé)", "양발 드리블 마법사 · 2025 월드 XI", "LW", PositionLine.Forward, 10,
                    178, 67, PreferredFoot.Left, 5,
                    HairStyleType.ShortCrop, hairBlack, skinDark,
                    blueMain, blueTrim, blueShorts, new Color(0.18f, 0.92f, 1.0f),
                    96, 96, 89, 87, 85, 90, 88, 89, 44, 70, 92,
                    SignatureCelebration.DembeleSleep, "나잇 나잇(잘 자) 수면 포즈")
                    .WithDribbleProfile(97, 94, 86, 5, AcceleRateType.Explosive)
                    .WithSkill(PlayerHissatsuType.IllusionBall, "일루전 볼", HissatsuCategory.Dribble, new Color(0.45f, 0.96f, 1.0f), 10f),

                // 2: RW — 라민 야말 #19
                BuildFixedPlayer(
                    "라민 야말 (Lamine Yamal)", "천재 왼발 윙어 · 2025 월드 XI", "RW", PositionLine.Forward, 19,
                    180, 72, PreferredFoot.Left, 3,
                    HairStyleType.LongDreads, hairBlack, skinTan,
                    blueMain, blueTrim, blueShorts, new Color(0.98f, 0.82f, 0.16f),
                    94, 97, 88, 85, 88, 95, 92, 90, 42, 72, 92,
                    SignatureCelebration.Yamal304, "304 핸드 사인 & 댄스")
                    .WithDribbleProfile(96, 94, 84, 5, AcceleRateType.Explosive)
                    .WithSkill(PlayerHissatsuType.BananaShot, "바나나 슛", HissatsuCategory.Shot, new Color(1.0f, 0.88f, 0.18f), 12f),

                // 3: LM — 주드 벨링엄 #5
                BuildFixedPlayer(
                    "주드 벨링엄 (Bellingham)", "박스 투 박스 에이스 · 2025 월드 XI", "LM", PositionLine.Midfielder, 5,
                    186, 75, PreferredFoot.Right, 4,
                    HairStyleType.ShortCrop, hairBlack, skinBrown,
                    blueMain, blueTrim, blueShorts, new Color(0.95f, 0.95f, 0.98f),
                    88, 90, 89, 88, 86, 85, 90, 91, 82, 90, 92,
                    SignatureCelebration.BellinghamStand, "양팔 수평 벨링엄 스탠드")
                    .WithDribbleProfile(92, 93, 91, 4, AcceleRateType.Controlled)
                    .WithSkill(PlayerHissatsuType.EmperorPenguin2, "황제 펭귄 2호", HissatsuCategory.Shot, new Color(0.76f, 0.34f, 1.0f), 13f),

                // 4: LCM — 페드리 #8
                BuildFixedPlayer(
                    "페드리 (Pedri)", "바르사 중원 마에스트로 · 2025 월드 XI", "LCM", PositionLine.Midfielder, 8,
                    174, 60, PreferredFoot.Right, 4,
                    HairStyleType.SidePart, hairDarkBrown, skinLight,
                    blueMain, blueTrim, blueShorts, new Color(0.24f, 0.90f, 0.55f),
                    86, 95, 80, 78, 82, 88, 84, 95, 78, 72, 91,
                    SignatureCelebration.PedriGlasses, "양손 안경 포즈")
                    .WithDribbleProfile(95, 97, 92, 4, AcceleRateType.Explosive)
                    .WithSkill(PlayerHissatsuType.HeavensTime, "헤븐즈 타임 슛", HissatsuCategory.Shot, new Color(1.0f, 0.90f, 0.42f), 12f),

                // 5: RCM — 비티냐 #17 (FC온라인 기준: 왼 3 - 오 5)
                BuildFixedPlayer(
                    "비티냐 (Vitinha)", "PSG 중원 사령관 · 2025 월드 XI", "RCM", PositionLine.Midfielder, 17,
                    172, 64, PreferredFoot.Right, 3,
                    HairStyleType.SidePart, hairDarkBrown, skinLight,
                    blueMain, blueTrim, blueShorts, new Color(0.96f, 0.45f, 0.12f),
                    85, 94, 81, 83, 88, 89, 84, 94, 80, 74, 90,
                    SignatureCelebration.KneeSlide, "무릎 슬라이딩 포효")
                    .WithDribbleProfile(94, 95, 90, 4, AcceleRateType.Explosive)
                    .WithSkill(PlayerHissatsuType.WindGodsDance, "에메랄드 스톰 슛", HissatsuCategory.Shot, new Color(0.28f, 1.0f, 0.72f), 12f),

                // 6: RM — 콜 파머 #20 (FC온라인 기준: 왼 5 - 오 3)
                BuildFixedPlayer(
                    "콜 파머 (Cole Palmer)", "콜드 왼발 플레이메이커 · 2025 월드 XI", "RM", PositionLine.Midfielder, 20,
                    185, 74, PreferredFoot.Left, 3,
                    HairStyleType.SidePart, hairBrown, skinLight,
                    blueMain, blueTrim, blueShorts, new Color(0.32f, 0.84f, 1.0f),
                    86, 91, 90, 86, 89, 92, 86, 91, 58, 75, 91,
                    SignatureCelebration.PalmerCold, "콜드(추위 떨기) 팔 문지르기")
                    .WithDribbleProfile(92, 94, 83, 4, AcceleRateType.Controlled)
                    .WithSkill(PlayerHissatsuType.EternalBlizzard, "이터널 블리자드", HissatsuCategory.Shot, new Color(0.54f, 0.92f, 1.0f), 13f)
                    .WithCustomModel("Models/Palmer/PalmerRigged", null),

                // 7: LCB — 누누 멘데스 #25 (FC온라인 기준: 왼 5 - 오 4)
                BuildFixedPlayer(
                    "누누 멘데스 (Nuno Mendes)", "폭발적 윙백 수비수 · 2025 월드 XI", "LCB", PositionLine.Defender, 25,
                    180, 70, PreferredFoot.Left, 4,
                    HairStyleType.ShortCrop, hairBlack, skinBrown,
                    blueMain, blueTrim, blueShorts, new Color(0.98f, 0.78f, 0.18f),
                    95, 89, 64, 81, 72, 82, 78, 85, 89, 85, 89,
                    SignatureCelebration.BackflipJump, "공중 백플립 점프")
                    .WithDribbleProfile(86, 85, 85, 4, AcceleRateType.Explosive)
                    .WithSkill(PlayerHissatsuType.ShippuuDash, "질풍 대시", HissatsuCategory.Dribble, new Color(0.22f, 0.78f, 1.0f), 9f),

                // 8: CB — 버질 반 다이크 #4
                BuildFixedPlayer(
                    "버질 반 다이크 (Van Dijk)", "통곡의 벽 센터백 · 2025 월드 XI", "CB", PositionLine.Defender, 4,
                    195, 92, PreferredFoot.Right, 3,
                    HairStyleType.TopKnotPonytail, hairBlack, skinTan,
                    blueMain, blueTrim, blueShorts, new Color(0.95f, 0.24f, 0.28f),
                    84, 78, 62, 85, 68, 70, 76, 84, 96, 96, 92,
                    SignatureCelebration.VanDijkChinStroke, "턱 쓰다듬기 포즈")
                    .WithDribbleProfile(73, 81, 78, 2, AcceleRateType.Lengthy)
                    .WithSkill(PlayerHissatsuType.TheWall, "더 월", HissatsuCategory.Defense, new Color(0.92f, 0.66f, 0.30f), 11f),

                // 9: RCB — 아슈라프 하키미 #2
                BuildFixedPlayer(
                    "아슈라프 하키미 (Hakimi)", "초고속 오버래핑 수비수 · 2025 월드 XI", "RCB", PositionLine.Defender, 2,
                    181, 73, PreferredFoot.Right, 4,
                    HairStyleType.SpikyCrest, hairBlack, skinTan,
                    blueMain, blueTrim, blueShorts, new Color(0.24f, 0.96f, 0.62f),
                    96, 90, 74, 84, 78, 84, 82, 86, 88, 84, 90,
                    SignatureCelebration.HakimiPenguin, "펭귄 뒤뚱뒤뚱 댄스")
                    .WithDribbleProfile(87, 86, 86, 4, AcceleRateType.Explosive)
                    .WithSkill(PlayerHissatsuType.KillerSlide, "킬러 슬라이드", HissatsuCategory.Defense, new Color(0.98f, 0.86f, 0.22f), 10f)
            };
        }

        public static PlayerProfile[] GetLegendsBestXIOutfield()
        {
            Color redMain = new Color(0.84f, 0.12f, 0.18f);
            Color redTrim = new Color(0.98f, 0.84f, 0.26f);
            Color redShorts = new Color(0.14f, 0.06f, 0.08f);

            Color skinLight = new Color(0.95f, 0.79f, 0.68f);
            Color skinTan = new Color(0.85f, 0.64f, 0.47f);
            Color skinBrown = new Color(0.58f, 0.39f, 0.26f);
            Color skinDark = new Color(0.35f, 0.22f, 0.15f);

            Color hairBlack = new Color(0.08f, 0.07f, 0.07f);
            Color hairDarkBrown = new Color(0.22f, 0.14f, 0.09f);
            Color hairBrown = new Color(0.42f, 0.27f, 0.15f);

            return new[]
            {
                // 0: ST — 호나우두 (R9) #9
                BuildFixedPlayer(
                    "호나우두 (Ronaldo R9)", "축구 황제 · 발롱도르 드림팀", "ST", PositionLine.Forward, 9,
                    183, 82, PreferredFoot.Right, 5,
                    HairStyleType.ShortCrop, hairBlack, skinTan,
                    redMain, redTrim, redShorts, new Color(0.18f, 0.72f, 1.0f),
                    97, 96, 98, 95, 89, 88, 94, 85, 42, 88, 97,
                    SignatureCelebration.R9FingerWag, "검지 흔들기(핑거왜그)")
                    .WithDribbleProfile(96, 95, 88, 5, AcceleRateType.Controlled)
                    .WithSkill(PlayerHissatsuType.BakunetsuStorm, "폭열 스톰", HissatsuCategory.Shot, new Color(1.0f, 0.30f, 0.08f), 13f),

                // 1: LW — 크리스티아누 호날두 #7 (실제 3D 모델링 유지 + 기본 프로시저럴 모션 적용!)
                BuildFixedPlayer(
                    "크리스티아누 호날두 (C. Ronaldo)", "역대 최다 득점자 · 발롱도르 드림팀", "LW", PositionLine.Forward, 7,
                    187, 83, PreferredFoot.Right, 4,
                    HairStyleType.SpikyCrest, hairDarkBrown, skinTan,
                    redMain, redTrim, redShorts, new Color(0.98f, 0.84f, 0.20f),
                    95, 92, 98, 98, 95, 90, 98, 86, 44, 92, 97,
                    SignatureCelebration.RonaldoSiu, "호우(SIUUU) 점프 반회전")
                    .WithDribbleProfile(92, 94, 86, 5, AcceleRateType.Controlled)
                    .WithCustomModel("Models/Ronaldo/RonaldoRigged", null)
                    .WithSkill(PlayerHissatsuType.FireTornado, "파이어 토네이도", HissatsuCategory.Shot, new Color(1.0f, 0.50f, 0.10f), 13f),

                // 2: RW — 리오넬 메시 #30 (바르사 데뷔 & PSG 공식 등번호, 중복 방지! 실제 3D 모델 적용)
                BuildFixedPlayer(
                    "리오넬 메시 (Lionel Messi)", "축구의 신 · 발롱도르 드림팀", "RW", PositionLine.Forward, 30,
                    170, 67, PreferredFoot.Left, 4,
                    HairStyleType.SidePart, hairDarkBrown, skinLight,
                    redMain, redTrim, redShorts, new Color(0.98f, 0.86f, 0.24f),
                    93, 99, 98, 91, 96, 99, 93, 98, 42, 74, 98,
                    SignatureCelebration.MessiSkyPoint, "양손 하늘 가리키기")
                    .WithDribbleProfile(99, 99, 96, 4, AcceleRateType.Explosive)
                    .WithCustomModel("Models/Messi/MessiRigged", null)
                    .WithSkill(PlayerHissatsuType.GodKnows, "갓 노우즈", HissatsuCategory.Shot, new Color(1.0f, 0.90f, 0.32f), 13f),

                // 3: LM — 디에고 마라도나 #19 (아르헨티나 대표팀 데뷔 등번호, 중복 방지!)
                BuildFixedPlayer(
                    "디에고 마라도나 (Maradona)", "아르헨티나 영웅 · 발롱도르 드림팀", "LM", PositionLine.Midfielder, 19,
                    165, 70, PreferredFoot.Left, 4,
                    HairStyleType.BigAfro, hairBlack, skinTan,
                    redMain, redTrim, redShorts, new Color(0.10f, 0.10f, 0.12f),
                    94, 99, 94, 90, 92, 96, 95, 96, 52, 82, 97,
                    SignatureCelebration.MaradonaCameraRoar, "1994 카메라 돌진 포효")
                    .WithDribbleProfile(98, 98, 97, 5, AcceleRateType.Explosive)
                    .WithSkill(PlayerHissatsuType.BunshinFeint, "팬텀 분신 슛", HissatsuCategory.Shot, new Color(0.68f, 0.42f, 1.0f), 12f),

                // 4: LCM — 사비 에르난데스 #6
                BuildFixedPlayer(
                    "사비 에르난데스 (Xavi)", "티키타카 설계자 · 발롱도르 드림팀", "LCM", PositionLine.Midfielder, 6,
                    170, 67, PreferredFoot.Right, 4,
                    HairStyleType.ShortCrop, hairDarkBrown, skinLight,
                    redMain, redTrim, redShorts, new Color(0.14f, 0.16f, 0.20f),
                    82, 95, 81, 80, 84, 92, 82, 99, 78, 72, 94,
                    SignatureCelebration.XaviKissBadge, "엠블럼 키스 & 환호")
                    .WithDribbleProfile(93, 98, 91, 4, AcceleRateType.Explosive)
                    .WithSkill(PlayerHissatsuType.LightningAccel, "라이트닝 캐논 슛", HissatsuCategory.Shot, new Color(0.28f, 0.90f, 1.0f), 12f),

                // 5: RCM — 로타어 마테우스 #8 (실제 3D 모델링 유지 + 기본 프로시저럴 모션 적용!)
                BuildFixedPlayer(
                    "로타어 마테우스 (Matthäus)", "독일 전차 중원 지배자 · 드림팀", "RCM", PositionLine.Midfielder, 8,
                    174, 71, PreferredFoot.Right, 4,
                    HairStyleType.SidePart, hairDarkBrown, skinLight,
                    redMain, redTrim, redShorts, new Color(0.12f, 0.12f, 0.14f),
                    90, 89, 86, 96, 95, 86, 86, 92, 92, 92, 95,
                    SignatureCelebration.FistPumpRoar, "독일 전차 어퍼컷 포효")
                    .WithDribbleProfile(88, 91, 92, 3, AcceleRateType.Controlled)
                    .WithCustomModel("Models/Matthaus/MatthausRigged", null)
                    .WithSkill(PlayerHissatsuType.TigerDrive, "타이거 드라이브", HissatsuCategory.Shot, new Color(1.0f, 0.68f, 0.12f), 13f),

                // 6: RM — 펠레 #10
                BuildFixedPlayer(
                    "펠레 (Pelé)", "영원한 축구 황제 · 발롱도르 드림팀", "RM", PositionLine.Midfielder, 10,
                    173, 70, PreferredFoot.Right, 5,
                    HairStyleType.ShortCrop, hairBlack, skinDark,
                    redMain, redTrim, redShorts, new Color(0.12f, 0.12f, 0.14f),
                    95, 97, 97, 94, 92, 92, 98, 95, 58, 86, 98,
                    SignatureCelebration.PeleFistJump, "1970 오른주먹 공중 펀치 점프")
                    .WithDribbleProfile(96, 96, 93, 5, AcceleRateType.Explosive)
                    .WithSkill(PlayerHissatsuType.TenkuuOtoshi, "천공 떨어뜨리기", HissatsuCategory.Shot, new Color(0.56f, 0.52f, 1.0f), 14f),

                // 7: LCB — 파올로 말디니 #3 (FC온라인 ICON 기준: 왼 4 - 오 5)
                BuildFixedPlayer(
                    "파올로 말디니 (Maldini)", "수비의 예술가 · 발롱도르 드림팀", "LCB", PositionLine.Defender, 3,
                    186, 83, PreferredFoot.Right, 4,
                    HairStyleType.HeadbandLong, hairDarkBrown, skinLight,
                    redMain, redTrim, redShorts, new Color(0.12f, 0.12f, 0.14f),
                    90, 86, 62, 82, 68, 76, 78, 86, 98, 92, 96,
                    SignatureCelebration.KneeSlide, "클래식 무릎 슬라이딩")
                    .WithDribbleProfile(79, 86, 85, 3, AcceleRateType.Lengthy)
                    .WithSkill(PlayerHissatsuType.SnowAngel, "스노우 엔젤", HissatsuCategory.Defense, new Color(0.62f, 0.94f, 1.0f), 10f),

                // 8: CB — 프란츠 베켄바우어 #5
                BuildFixedPlayer(
                    "프란츠 베켄바우어 (Beckenbauer)", "카이저 리베로 · 발롱도르 드림팀", "CB", PositionLine.Defender, 5,
                    181, 75, PreferredFoot.Right, 4,
                    HairStyleType.SidePart, hairBrown, skinLight,
                    redMain, redTrim, redShorts, new Color(0.12f, 0.12f, 0.14f),
                    88, 90, 74, 86, 82, 86, 84, 94, 97, 90, 96,
                    SignatureCelebration.KaiserSalute, "카이저 황제 경례")
                    .WithDribbleProfile(86, 92, 88, 4, AcceleRateType.Controlled)
                    .WithSkill(PlayerHissatsuType.IronWall, "아이언 월", HissatsuCategory.Defense, new Color(0.78f, 0.86f, 0.96f), 11f),

                // 9: RCB — 카푸 #2
                BuildFixedPlayer(
                    "카푸 (Cafu)", "지치지 않는 폭주기관차 · 드림팀", "RCB", PositionLine.Defender, 2,
                    176, 75, PreferredFoot.Right, 4,
                    HairStyleType.ShortCrop, hairBlack, skinBrown,
                    redMain, redTrim, redShorts, new Color(0.98f, 0.84f, 0.20f),
                    94, 92, 72, 84, 78, 88, 82, 89, 93, 90, 94,
                    SignatureCelebration.CafuSambaDance, "브라질 삼바 숄더 댄스")
                    .WithDribbleProfile(88, 87, 88, 4, AcceleRateType.Controlled)
                    .WithSkill(PlayerHissatsuType.IgniteSteal, "이그나이트 스틸", HissatsuCategory.Defense, new Color(1.0f, 0.42f, 0.14f), 10f)
            };
        }

        private static readonly Color[] SkinTones =
        {
            new Color(0.96f, 0.80f, 0.69f),
            new Color(0.91f, 0.73f, 0.58f),
            new Color(0.82f, 0.61f, 0.44f),
            new Color(0.65f, 0.45f, 0.31f),
            new Color(0.45f, 0.30f, 0.21f),
            new Color(0.32f, 0.21f, 0.15f)
        };

        private static readonly Color[] HairColors =
        {
            new Color(0.09f, 0.08f, 0.08f), // 흑발
            new Color(0.24f, 0.15f, 0.09f), // 다크 브라운
            new Color(0.45f, 0.28f, 0.14f), // 체스트넛 브라운
            new Color(0.92f, 0.80f, 0.38f), // 금발
            new Color(0.92f, 0.92f, 0.95f), // 플래티넘 실버
            new Color(0.85f, 0.25f, 0.35f), // 개성 레드/핑크
            new Color(0.20f, 0.65f, 0.95f), // 네온 블루
            new Color(0.95f, 0.55f, 0.15f)  // 오렌지 골드
        };

        private static readonly Color[] BootColors =
        {
            new Color(1.0f, 0.30f, 0.12f),
            new Color(0.15f, 0.95f, 0.55f),
            new Color(0.98f, 0.88f, 0.15f),
            new Color(0.25f, 0.70f, 1.0f),
            new Color(0.95f, 0.20f, 0.75f),
            new Color(0.96f, 0.96f, 0.96f)
        };

        public static PlayerProfile GenerateRandom(bool isPlayerTeam, string excludeName = null)
        {
            var p = new PlayerProfile();

            // 이름 중복 방지 랜덤 선택
            string chosenName = FamousNames[UnityEngine.Random.Range(0, FamousNames.Length)];
            int guard = 0;
            while (!string.IsNullOrEmpty(excludeName) && chosenName == excludeName && guard++ < 20)
            {
                chosenName = FamousNames[UnityEngine.Random.Range(0, FamousNames.Length)];
            }
            p.playerName = chosenName;
            p.jerseyNumber = UnityEngine.Random.Range(7, 31);

            // 아키타입 랜덤 결정 (매 판마다 개성 확실한 체감 부여)
            int archetype = UnityEngine.Random.Range(0, 6);
            switch (archetype)
            {
                case 0: // 작고 날렵한 크랙 드리블러
                    p.archetypeTag = "⚡ 초민첩 드리블러";
                    p.heightCm = UnityEngine.Random.Range(164, 175);
                    p.weightKg = Mathf.RoundToInt(Mathf.Lerp(57f, 68f, UnityEngine.Random.value));
                    p.pace = UnityEngine.Random.Range(86, 99);
                    p.agility = UnityEngine.Random.Range(88, 99);
                    p.finishing = UnityEngine.Random.Range(74, 93);
                    p.shotPower = UnityEngine.Random.Range(68, 86);
                    p.longShots = UnityEngine.Random.Range(68, 88);
                    p.curve = UnityEngine.Random.Range(78, 96);
                    p.acrobatics = UnityEngine.Random.Range(80, 96);
                    p.physical = UnityEngine.Random.Range(52, 74);
                    break;

                case 1: // 아크로바틱 스페셜리스트 (오버헤드킥 장인)
                    p.archetypeTag = "🤸 아크로바틱 폭격기";
                    p.heightCm = UnityEngine.Random.Range(176, 193);
                    p.weightKg = Mathf.RoundToInt(Mathf.Lerp(70f, 85f, UnityEngine.Random.value));
                    p.pace = UnityEngine.Random.Range(78, 94);
                    p.agility = UnityEngine.Random.Range(80, 95);
                    p.finishing = UnityEngine.Random.Range(84, 98);
                    p.shotPower = UnityEngine.Random.Range(82, 97);
                    p.longShots = UnityEngine.Random.Range(72, 90);
                    p.curve = UnityEngine.Random.Range(70, 90);
                    p.acrobatics = UnityEngine.Random.Range(90, 99);
                    p.physical = UnityEngine.Random.Range(74, 92);
                    break;

                case 2: // 감아차기 & 중거리 스나이퍼
                    p.archetypeTag = "🌀 감아차기 마에스트로";
                    p.heightCm = UnityEngine.Random.Range(170, 185);
                    p.weightKg = Mathf.RoundToInt(Mathf.Lerp(64f, 79f, UnityEngine.Random.value));
                    p.pace = UnityEngine.Random.Range(75, 92);
                    p.agility = UnityEngine.Random.Range(78, 94);
                    p.finishing = UnityEngine.Random.Range(80, 96);
                    p.shotPower = UnityEngine.Random.Range(78, 94);
                    p.longShots = UnityEngine.Random.Range(88, 99);
                    p.curve = UnityEngine.Random.Range(90, 99);
                    p.acrobatics = UnityEngine.Random.Range(74, 92);
                    p.physical = UnityEngine.Random.Range(64, 84);
                    break;

                case 3: // 장신 헤비급 전차 스트라이커
                    p.archetypeTag = "💥 헤비급 캐논 전차";
                    p.heightCm = UnityEngine.Random.Range(189, 202);
                    p.weightKg = Mathf.RoundToInt(Mathf.Lerp(86f, 98f, UnityEngine.Random.value));
                    p.pace = UnityEngine.Random.Range(72, 89);
                    p.agility = UnityEngine.Random.Range(56, 76);
                    p.finishing = UnityEngine.Random.Range(84, 98);
                    p.shotPower = UnityEngine.Random.Range(90, 99);
                    p.longShots = UnityEngine.Random.Range(78, 95);
                    p.curve = UnityEngine.Random.Range(60, 82);
                    p.acrobatics = UnityEngine.Random.Range(76, 95);
                    p.physical = UnityEngine.Random.Range(88, 99);
                    break;

                case 4: // 중거리 레이저 포격수
                    p.archetypeTag = "🚀 중거리 레이저포";
                    p.heightCm = UnityEngine.Random.Range(178, 190);
                    p.weightKg = Mathf.RoundToInt(Mathf.Lerp(73f, 86f, UnityEngine.Random.value));
                    p.pace = UnityEngine.Random.Range(74, 90);
                    p.agility = UnityEngine.Random.Range(70, 88);
                    p.finishing = UnityEngine.Random.Range(78, 94);
                    p.shotPower = UnityEngine.Random.Range(89, 99);
                    p.longShots = UnityEngine.Random.Range(89, 99);
                    p.curve = UnityEngine.Random.Range(78, 95);
                    p.acrobatics = UnityEngine.Random.Range(75, 92);
                    p.physical = UnityEngine.Random.Range(76, 92);
                    break;

                default: // 올라운더 밸런스형
                    p.archetypeTag = "👑 육각형 올라운더";
                    p.heightCm = UnityEngine.Random.Range(174, 188);
                    p.weightKg = Mathf.RoundToInt(Mathf.Lerp(68f, 83f, UnityEngine.Random.value));
                    p.pace = UnityEngine.Random.Range(76, 95);
                    p.agility = UnityEngine.Random.Range(76, 95);
                    p.finishing = UnityEngine.Random.Range(76, 96);
                    p.shotPower = UnityEngine.Random.Range(76, 96);
                    p.longShots = UnityEngine.Random.Range(75, 95);
                    p.curve = UnityEngine.Random.Range(75, 95);
                    p.acrobatics = UnityEngine.Random.Range(78, 96);
                    p.physical = UnityEngine.Random.Range(72, 92);
                    break;
            }

            // 주발 랜덤 (오른발 68%, 왼발 32%) & 약발 등급 (2~4성 위주)
            p.preferredFoot = UnityEngine.Random.value < 0.68f ? PreferredFoot.Right : PreferredFoot.Left;
            p.weakFootStars = UnityEngine.Random.Range(2, 5); // 2, 3, 4성

            // 외형 완전 랜덤
            var hairValues = (HairStyleType[])Enum.GetValues(typeof(HairStyleType));
            p.hairStyle = hairValues[UnityEngine.Random.Range(0, hairValues.Length)];
            p.hairColor = HairColors[UnityEngine.Random.Range(0, HairColors.Length)];
            p.skinColor = SkinTones[UnityEngine.Random.Range(0, SkinTones.Length)];
            p.bootColor = BootColors[UnityEngine.Random.Range(0, BootColors.Length)];

            if (isPlayerTeam)
            {
                // 플레이어 팀: 청량한 로얄 블루/시안/화이트 계열 랜덤 조합
                Color[] homePrimaries =
                {
                    new Color(0.10f, 0.42f, 0.95f),
                    new Color(0.08f, 0.68f, 0.88f),
                    new Color(0.16f, 0.22f, 0.68f),
                    new Color(0.95f, 0.96f, 0.99f)
                };
                p.jerseyPrimaryColor = homePrimaries[UnityEngine.Random.Range(0, homePrimaries.Length)];
                p.jerseySecondaryColor = new Color(0.98f, 0.84f, 0.22f);
                p.shortsColor = new Color(0.09f, 0.13f, 0.24f);
            }
            else
            {
                // AI 팀: 강렬한 크림슨 레드/오렌지/퍼플 계열 (플레이어와 확실히 구분)
                Color[] awayPrimaries =
                {
                    new Color(0.90f, 0.16f, 0.22f),
                    new Color(0.95f, 0.42f, 0.10f),
                    new Color(0.62f, 0.14f, 0.82f),
                    new Color(0.95f, 0.78f, 0.12f)
                };
                p.jerseyPrimaryColor = awayPrimaries[UnityEngine.Random.Range(0, awayPrimaries.Length)];
                p.jerseySecondaryColor = new Color(0.12f, 0.12f, 0.15f);
                p.shortsColor = new Color(0.14f, 0.10f, 0.14f);
            }

            p.passing = UnityEngine.Random.Range(72, 90);
            p.defense = UnityEngine.Random.Range(32, 52); // 공격수는 수비 스탯이 낮음!
            p.dribbling = Mathf.Clamp(Mathf.RoundToInt(p.agility * 0.65f + p.pace * 0.25f + UnityEngine.Random.Range(4, 14)), 68, 98);
            p.ballControl = Mathf.Clamp(Mathf.RoundToInt(p.agility * 0.55f + p.passing * 0.35f + UnityEngine.Random.Range(2, 12)), 68, 98);
            p.balance = Mathf.Clamp(Mathf.RoundToInt(p.agility * 0.50f + p.physical * 0.30f + (p.PhysicalNimbleness - 0.8f) * 40f), 58, 97);
            p.positionCode = "ST";
            p.positionLine = PositionLine.Forward;

            p.overall = Mathf.RoundToInt(
                (p.pace * 0.14f) +
                (p.agility * 0.13f) +
                (p.finishing * 0.22f) +
                (p.shotPower * 0.15f) +
                (p.longShots * 0.10f) +
                (p.curve * 0.11f) +
                (p.acrobatics * 0.10f) +
                (p.physical * 0.05f)
            );

            return p;
        }

        /// <summary>
        /// 11 vs 11 포메이션 슬롯(공격수 / 미드필더 / 수비수)에 맞춰 포지션별 특화 스탯(공격수는 공격 높고 수비 낮음, 수비수는 수비 높고 공격 낮음, 미드필더는 패스·시야 특화) 생성!
        /// </summary>
        public static PlayerProfile GenerateProfileForSlot(
            bool isPlayerTeam,
            FormationSlot slot,
            int slotIndex,
            System.Collections.Generic.HashSet<string> usedNames,
            PlayerProfile teamLeaderProfile = null)
        {
            if (slotIndex == 0 && teamLeaderProfile != null)
            {
                teamLeaderProfile.positionCode = slot.positionCode;
                teamLeaderProfile.positionLine = slot.line;
                return teamLeaderProfile;
            }

            if (slot.line == PositionLine.Forward)
            {
                PlayerProfile fwd = GenerateRandom(isPlayerTeam);
                string chosen = PickUniqueName(FamousNames, usedNames);
                fwd.playerName = chosen;
                fwd.positionCode = slot.positionCode;
                fwd.positionLine = PositionLine.Forward;

                int[] fwdNumbers = { 7, 9, 10, 11, 14, 17, 20, 21 };
                fwd.jerseyNumber = fwdNumbers[(slotIndex * 2 + UnityEngine.Random.Range(0, 3)) % fwdNumbers.Length];

                // 공격수 특화: 공격 스탯(결정력·슛파워·아크로바틱·커브) 매우 높고, 수비 스탯(defense)은 확실히 낮음!
                fwd.finishing = UnityEngine.Random.Range(82, 98);
                fwd.shotPower = UnityEngine.Random.Range(80, 97);
                fwd.acrobatics = UnityEngine.Random.Range(80, 98);
                fwd.passing = UnityEngine.Random.Range(70, 86);
                fwd.defense = UnityEngine.Random.Range(30, 50);

                ApplyTeamKitColors(fwd, isPlayerTeam, teamLeaderProfile);
                fwd.overall = Mathf.RoundToInt(
                    fwd.pace * 0.16f + fwd.agility * 0.14f + fwd.finishing * 0.26f +
                    fwd.shotPower * 0.16f + fwd.curve * 0.12f + fwd.acrobatics * 0.10f + fwd.physical * 0.06f);
                return fwd;
            }

            if (slot.line == PositionLine.Midfielder)
            {
                var mid = new PlayerProfile();
                mid.playerName = PickUniqueName(FamousMidfielderNames, usedNames);
                mid.positionCode = slot.positionCode;
                mid.positionLine = PositionLine.Midfielder;

                int[] midNumbers = { 6, 8, 10, 13, 16, 18, 22, 25 };
                mid.jerseyNumber = midNumbers[(slotIndex * 3 + UnityEngine.Random.Range(0, 3)) % midNumbers.Length];

                bool isDefensiveMid = slot.positionCode.Contains("DM");
                bool isAttackingMid = slot.positionCode.Contains("AM");
                bool isWideMid = slot.positionCode == "LM" || slot.positionCode == "RM" || slot.positionCode == "LWB" || slot.positionCode == "RWB";

                if (isDefensiveMid)
                {
                    mid.archetypeTag = "🛡️ 중원 진공청소기 (수비형 MF)";
                    mid.heightCm = UnityEngine.Random.Range(180, 192);
                    mid.weightKg = UnityEngine.Random.Range(75, 87);
                    mid.pace = UnityEngine.Random.Range(74, 87);
                    mid.agility = UnityEngine.Random.Range(75, 88);
                    mid.passing = UnityEngine.Random.Range(84, 96);
                    mid.defense = UnityEngine.Random.Range(80, 93);
                    mid.physical = UnityEngine.Random.Range(80, 94);
                    mid.finishing = UnityEngine.Random.Range(46, 65);
                    mid.shotPower = UnityEngine.Random.Range(74, 90);
                    mid.longShots = UnityEngine.Random.Range(72, 89);
                    mid.curve = UnityEngine.Random.Range(70, 86);
                    mid.acrobatics = UnityEngine.Random.Range(55, 74);
                }
                else if (isAttackingMid)
                {
                    mid.archetypeTag = "🎨 천재 플레이메이커 (공격형 MF)";
                    mid.heightCm = UnityEngine.Random.Range(170, 184);
                    mid.weightKg = UnityEngine.Random.Range(64, 77);
                    mid.pace = UnityEngine.Random.Range(78, 92);
                    mid.agility = UnityEngine.Random.Range(86, 98);
                    mid.passing = UnityEngine.Random.Range(88, 99);
                    mid.curve = UnityEngine.Random.Range(85, 98);
                    mid.longShots = UnityEngine.Random.Range(82, 96);
                    mid.finishing = UnityEngine.Random.Range(74, 88);
                    mid.shotPower = UnityEngine.Random.Range(75, 90);
                    mid.acrobatics = UnityEngine.Random.Range(74, 90);
                    mid.defense = UnityEngine.Random.Range(44, 62);
                    mid.physical = UnityEngine.Random.Range(60, 76);
                }
                else if (isWideMid)
                {
                    mid.archetypeTag = "⚡ 측면 크로스 스페셜리스트";
                    mid.heightCm = UnityEngine.Random.Range(171, 183);
                    mid.weightKg = UnityEngine.Random.Range(65, 76);
                    mid.pace = UnityEngine.Random.Range(85, 97);
                    mid.agility = UnityEngine.Random.Range(84, 96);
                    mid.passing = UnityEngine.Random.Range(82, 95);
                    mid.curve = UnityEngine.Random.Range(82, 96);
                    mid.finishing = UnityEngine.Random.Range(66, 82);
                    mid.shotPower = UnityEngine.Random.Range(72, 88);
                    mid.longShots = UnityEngine.Random.Range(70, 86);
                    mid.acrobatics = UnityEngine.Random.Range(70, 86);
                    mid.defense = UnityEngine.Random.Range(58, 76);
                    mid.physical = UnityEngine.Random.Range(64, 80);
                }
                else
                {
                    mid.archetypeTag = "🧭 육각형 박스토박스 미드필더";
                    mid.heightCm = UnityEngine.Random.Range(175, 187);
                    mid.weightKg = UnityEngine.Random.Range(70, 82);
                    mid.pace = UnityEngine.Random.Range(77, 90);
                    mid.agility = UnityEngine.Random.Range(80, 93);
                    mid.passing = UnityEngine.Random.Range(85, 97);
                    mid.curve = UnityEngine.Random.Range(78, 93);
                    mid.longShots = UnityEngine.Random.Range(78, 94);
                    mid.shotPower = UnityEngine.Random.Range(76, 92);
                    mid.finishing = UnityEngine.Random.Range(64, 79);
                    mid.acrobatics = UnityEngine.Random.Range(66, 82);
                    mid.defense = UnityEngine.Random.Range(68, 82);
                    mid.physical = UnityEngine.Random.Range(72, 88);
                }

                mid.preferredFoot = slot.normLaneZ < -0.25f
                    ? PreferredFoot.Left
                    : (slot.normLaneZ > 0.25f ? PreferredFoot.Right : (UnityEngine.Random.value < 0.7f ? PreferredFoot.Right : PreferredFoot.Left));
                mid.weakFootStars = UnityEngine.Random.Range(3, 5);

                var hairValues = (HairStyleType[])Enum.GetValues(typeof(HairStyleType));
                mid.hairStyle = hairValues[UnityEngine.Random.Range(0, hairValues.Length)];
                mid.hairColor = HairColors[UnityEngine.Random.Range(0, HairColors.Length)];
                mid.skinColor = SkinTones[UnityEngine.Random.Range(0, SkinTones.Length)];
                mid.bootColor = BootColors[UnityEngine.Random.Range(0, BootColors.Length)];

                ApplyTeamKitColors(mid, isPlayerTeam, teamLeaderProfile);
                mid.dribbling = Mathf.Clamp(Mathf.RoundToInt(mid.agility * 0.58f + mid.passing * 0.35f + UnityEngine.Random.Range(3, 12)), 72, 98);
                mid.ballControl = Mathf.Clamp(Mathf.RoundToInt(mid.passing * 0.52f + mid.agility * 0.44f + UnityEngine.Random.Range(2, 10)), 74, 99);
                mid.balance = Mathf.Clamp(Mathf.RoundToInt(mid.agility * 0.52f + mid.physical * 0.36f + (mid.PhysicalNimbleness - 0.8f) * 35f), 65, 96);
                mid.overall = Mathf.RoundToInt(
                    mid.passing * 0.26f + mid.agility * 0.16f + mid.pace * 0.14f +
                    mid.curve * 0.14f + mid.longShots * 0.12f + mid.defense * 0.10f + mid.physical * 0.08f);
                return mid;
            }

            // Defender (수비수: 수비력·몸싸움 최상급, 공격 스탯은 확실히 낮음!)
            PlayerProfile def = GenerateRandomDefender(isPlayerTeam, usedNames, teamLeaderProfile, slotIndex);
            def.positionCode = slot.positionCode;
            def.positionLine = PositionLine.Defender;
            return def;
        }

        private static string PickUniqueName(string[] pool, System.Collections.Generic.HashSet<string> usedNames)
        {
            string chosen = pool[UnityEngine.Random.Range(0, pool.Length)];
            int guard = 0;
            while (usedNames != null && usedNames.Contains(chosen) && guard++ < 50)
            {
                chosen = pool[UnityEngine.Random.Range(0, pool.Length)];
            }
            usedNames?.Add(chosen);
            return chosen;
        }

        private static void ApplyTeamKitColors(PlayerProfile p, bool isPlayerTeam, PlayerProfile teamLeaderProfile)
        {
            if (teamLeaderProfile != null)
            {
                p.jerseyPrimaryColor = teamLeaderProfile.jerseyPrimaryColor;
                p.jerseySecondaryColor = teamLeaderProfile.jerseySecondaryColor;
                p.shortsColor = teamLeaderProfile.shortsColor;
            }
            else if (isPlayerTeam)
            {
                p.jerseyPrimaryColor = new Color(0.10f, 0.42f, 0.95f);
                p.jerseySecondaryColor = new Color(0.98f, 0.84f, 0.22f);
                p.shortsColor = new Color(0.09f, 0.13f, 0.24f);
            }
            else
            {
                p.jerseyPrimaryColor = new Color(0.90f, 0.16f, 0.22f);
                p.jerseySecondaryColor = new Color(0.12f, 0.12f, 0.15f);
                p.shortsColor = new Color(0.14f, 0.10f, 0.14f);
            }
        }

        /// <summary>
        /// 5대5 매치용 팀당 3명의 자동 수비수 AI 프로필 랜덤 생성 (유명 수비수 이름 + 팀 유니폼 통일 + 수비 체격·피지컬 특화)
        /// </summary>
        public static PlayerProfile GenerateRandomDefender(
            bool isPlayerTeam,
            System.Collections.Generic.HashSet<string> usedNames,
            PlayerProfile teamLeaderProfile,
            int defenderIndex)
        {
            var p = new PlayerProfile();

            string chosenName = FamousDefenderNames[UnityEngine.Random.Range(0, FamousDefenderNames.Length)];
            int guard = 0;
            while (usedNames != null && usedNames.Contains(chosenName) && guard++ < 40)
            {
                chosenName = FamousDefenderNames[UnityEngine.Random.Range(0, FamousDefenderNames.Length)];
            }
            usedNames?.Add(chosenName);
            p.playerName = chosenName;

            int[] defNumbers = { 2, 3, 4, 5, 6, 15, 19, 23, 24 };
            p.jerseyNumber = defNumbers[(defenderIndex * 3 + UnityEngine.Random.Range(0, 3)) % defNumbers.Length];

            int defArchetype = UnityEngine.Random.Range(0, 3);
            switch (defArchetype)
            {
                case 0: // 철벽 센터백 (피지컬 & 몸싸움 최강)
                    p.archetypeTag = "🛡️ 철벽 파이터 수비수";
                    p.heightCm = UnityEngine.Random.Range(186, 197);
                    p.weightKg = UnityEngine.Random.Range(82, 94);
                    p.pace = UnityEngine.Random.Range(76, 89);
                    p.agility = UnityEngine.Random.Range(68, 83);
                    p.physical = UnityEngine.Random.Range(86, 98);
                    break;
                case 1: // 초고속 풀백/스토퍼 (대인 추격 특화)
                    p.archetypeTag = "⚡ 초고속 추격 수비수";
                    p.heightCm = UnityEngine.Random.Range(176, 185);
                    p.weightKg = UnityEngine.Random.Range(70, 80);
                    p.pace = UnityEngine.Random.Range(86, 97);
                    p.agility = UnityEngine.Random.Range(82, 94);
                    p.physical = UnityEngine.Random.Range(74, 88);
                    break;
                default: // 빌드업 수비형 미드필더/스위퍼
                    p.archetypeTag = "🧭 빌드업 커맨더 수비";
                    p.heightCm = UnityEngine.Random.Range(180, 190);
                    p.weightKg = UnityEngine.Random.Range(75, 86);
                    p.pace = UnityEngine.Random.Range(78, 91);
                    p.agility = UnityEngine.Random.Range(76, 90);
                    p.physical = UnityEngine.Random.Range(80, 94);
                    break;
            }

            // 수비수 특화: 수비력(defense 85~98)과 몸싸움은 최상급이지만, 공격 스탯(결정력 32~52, 아크로바틱 38~56)은 확실히 낮음!
            p.defense = UnityEngine.Random.Range(85, 98);
            p.passing = UnityEngine.Random.Range(68, 84);
            p.finishing = UnityEngine.Random.Range(32, 52);
            p.shotPower = UnityEngine.Random.Range(64, 82);
            p.longShots = UnityEngine.Random.Range(38, 58);
            p.curve = UnityEngine.Random.Range(42, 64);
            p.acrobatics = UnityEngine.Random.Range(38, 56);
            p.dribbling = Mathf.Clamp(Mathf.RoundToInt(p.agility * 0.55f + p.passing * 0.35f), 62, 90);
            p.ballControl = Mathf.Clamp(Mathf.RoundToInt(p.passing * 0.50f + p.agility * 0.45f), 66, 91);
            p.balance = Mathf.Clamp(Mathf.RoundToInt(p.agility * 0.45f + p.physical * 0.45f), 68, 94);
            p.positionCode = "CB";
            p.positionLine = PositionLine.Defender;

            p.preferredFoot = defenderIndex == 0
                ? PreferredFoot.Left
                : (defenderIndex == 2 ? PreferredFoot.Right : (UnityEngine.Random.value < 0.7f ? PreferredFoot.Right : PreferredFoot.Left));
            p.weakFootStars = UnityEngine.Random.Range(2, 5);

            var hairValues = (HairStyleType[])Enum.GetValues(typeof(HairStyleType));
            p.hairStyle = hairValues[UnityEngine.Random.Range(0, hairValues.Length)];
            p.hairColor = HairColors[UnityEngine.Random.Range(0, HairColors.Length)];
            p.skinColor = SkinTones[UnityEngine.Random.Range(0, SkinTones.Length)];
            p.bootColor = BootColors[UnityEngine.Random.Range(0, BootColors.Length)];

            // 1인칭 시점에서 아군/적군이 0.1초 만에 구분되도록 팀 대표 선수와 유니폼 컬러 통일!
            if (teamLeaderProfile != null)
            {
                p.jerseyPrimaryColor = teamLeaderProfile.jerseyPrimaryColor;
                p.jerseySecondaryColor = teamLeaderProfile.jerseySecondaryColor;
                p.shortsColor = teamLeaderProfile.shortsColor;
            }
            else if (isPlayerTeam)
            {
                p.jerseyPrimaryColor = new Color(0.10f, 0.42f, 0.95f);
                p.jerseySecondaryColor = new Color(0.98f, 0.84f, 0.22f);
                p.shortsColor = new Color(0.09f, 0.13f, 0.24f);
            }
            else
            {
                p.jerseyPrimaryColor = new Color(0.90f, 0.16f, 0.22f);
                p.jerseySecondaryColor = new Color(0.12f, 0.12f, 0.15f);
                p.shortsColor = new Color(0.14f, 0.10f, 0.14f);
            }

            p.overall = Mathf.RoundToInt(
                (p.defense * 0.36f) +
                (p.physical * 0.26f) +
                (p.pace * 0.18f) +
                (p.agility * 0.10f) +
                (p.passing * 0.10f)
            );

            return p;
        }

        /// <summary>
        /// 11 vs 11 매치용 골키퍼(#1 GK) 랜덤 프로필 생성 (선발 11인 중 첫 번째로 소개!)
        /// </summary>
        public static PlayerProfile GenerateGoalkeeperProfile(
            bool isPlayerTeam,
            System.Collections.Generic.HashSet<string> usedNames = null)
        {
            var p = new PlayerProfile();

            string chosenName = FamousGoalkeeperNames[UnityEngine.Random.Range(0, FamousGoalkeeperNames.Length)];
            int guard = 0;
            while (usedNames != null && usedNames.Contains(chosenName) && guard++ < 40)
            {
                chosenName = FamousGoalkeeperNames[UnityEngine.Random.Range(0, FamousGoalkeeperNames.Length)];
            }
            usedNames?.Add(chosenName);

            p.playerName = chosenName;
            p.jerseyNumber = 1;
            p.positionCode = "GK";
            p.positionLine = PositionLine.Goalkeeper;
            p.archetypeTag = "🧤 월드클래스 수문장 (GK)";

            p.heightCm = UnityEngine.Random.Range(188, 200);
            p.weightKg = UnityEngine.Random.Range(82, 94);
            p.preferredFoot = UnityEngine.Random.value < 0.78f ? PreferredFoot.Right : PreferredFoot.Left;
            p.weakFootStars = UnityEngine.Random.Range(3, 5);

            // 골키퍼 특화 스탯: 수비(선방·위치선정), 민첩성(반사신경), 피지컬(공중볼), 패스(롱킥 배급) 높음 / 공격 결정력 낮음
            p.defense = UnityEngine.Random.Range(88, 98);
            p.agility = UnityEngine.Random.Range(85, 97);
            p.physical = UnityEngine.Random.Range(84, 96);
            p.passing = UnityEngine.Random.Range(78, 92);
            p.shotPower = UnityEngine.Random.Range(82, 95);
            p.pace = UnityEngine.Random.Range(64, 78);
            p.finishing = UnityEngine.Random.Range(25, 42);
            p.longShots = UnityEngine.Random.Range(30, 48);
            p.curve = UnityEngine.Random.Range(55, 76);
            p.acrobatics = UnityEngine.Random.Range(82, 95);
            p.dribbling = UnityEngine.Random.Range(58, 76);
            p.ballControl = UnityEngine.Random.Range(68, 84);
            p.balance = UnityEngine.Random.Range(74, 90);

            var hairValues = (HairStyleType[])Enum.GetValues(typeof(HairStyleType));
            p.hairStyle = hairValues[UnityEngine.Random.Range(0, hairValues.Length)];
            p.hairColor = HairColors[UnityEngine.Random.Range(0, HairColors.Length)];
            p.skinColor = SkinTones[UnityEngine.Random.Range(0, SkinTones.Length)];
            p.bootColor = BootColors[UnityEngine.Random.Range(0, BootColors.Length)];

            if (isPlayerTeam)
            {
                p.jerseyPrimaryColor = new Color(0.14f, 0.82f, 0.42f);
                p.jerseySecondaryColor = new Color(0.98f, 0.90f, 0.25f);
                p.shortsColor = new Color(0.08f, 0.16f, 0.12f);
            }
            else
            {
                p.jerseyPrimaryColor = new Color(0.96f, 0.56f, 0.12f);
                p.jerseySecondaryColor = new Color(0.15f, 0.15f, 0.18f);
                p.shortsColor = new Color(0.12f, 0.12f, 0.15f);
            }

            p.overall = Mathf.RoundToInt(
                (p.defense * 0.42f) +
                (p.agility * 0.26f) +
                (p.physical * 0.18f) +
                (p.passing * 0.14f)
            );

            return p;
        }
    }
}

