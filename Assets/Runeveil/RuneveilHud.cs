using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace Runeveil
{
    public sealed class RuneveilHud : MonoBehaviour
    {
        private const float PanelDistance = 1.65f;
        private const float SpatialScale = 0.00082f;
        private const int BossBarWidth = 416;
        private const int LifeBarWidth = 260;
        private const float VictoryFadeSeconds = 0.70f;

        private static readonly Color32 Ink = new Color32(36, 26, 46, 244);
        private static readonly Color32 Tile = new Color32(56, 41, 64, 255);
        private static readonly Color32 Edge = new Color32(137, 104, 112, 255);
        private static readonly Color32 Gold = new Color32(253, 200, 124, 255);
        private static readonly Color32 Paper = new Color32(255, 235, 207, 255);
        private static readonly Color32 Muted = new Color32(211, 191, 210, 255);
        private static readonly Color32 Mint = new Color32(159, 242, 206, 255);

        private Camera view;
        private RectTransform canvasRect;
        private Font font;
        private Vector3 spatialOrigin;
        private Quaternion spatialRotation;
        private float desktopAspect;
        private float desktopFieldOfView;
        private bool spatial;

        private RectTransform boss;
        private RectTransform guide;
        private RectTransform vitality;
        private RectTransform targeting;
        private RectTransform action;
        private RectTransform notice;
        private CanvasGroup victoryIllustration;
        private float victoryFadeElapsed;
        private Image actionFill;
        private Text actionText;
        private Text bossHpText;
        private RectTransform bossFill;
        private Text guideControls;
        private Text wardText;
        private Text playerHpText;
        private RectTransform playerHpFill;
        private int currentPlayerHp = -1;
#if RUNEVEIL_ANDROID_XR
        private RectTransform playerCanvas;
        private bool playerCanvasStereoPlaced;
#endif
        private Text focusText;
        private Text spellText;
        private Text noticeText;
        private bool actionFocused;
        private string controlHint;
        private string currentAction;
        private int currentBossHp = -1;

        private RectTransform handCard;
        private Text handLabel;
        private Vector3? handPosition;
        private bool inkBeingDrawn;
        private LineRenderer stroke;
        private Material strokeMaterial;

        private const float CooldownTileHeight = 70f;
        private RectTransform cooldowns;
        private readonly RectTransform[] cooldownShades = new RectTransform[(int)Spell.Barrier + 1];
        private readonly Text[] cooldownTimes = new Text[(int)Spell.Barrier + 1];
        private readonly int[] cooldownTenths = new int[(int)Spell.Barrier + 1];

        private const float PinchBarWidth = 180f;
        private const float PinchBarLeft = -125f;
        private RectTransform pinchMeter;
        private readonly PinchRow[] pinchRows = new PinchRow[2];

        private struct PinchRow
        {
            public Text Name;
            public RectTransform Fill;
            public Image FillImage;
            public RectTransform StartMark;
            public RectTransform ReleaseMark;
            public Text Detail;
        }

        public void Initialize(Camera camera, Transform spatialReference)
        {
            view = camera;
            spatialOrigin = spatialReference.position;
            Vector3 facing = Vector3.ProjectOnPlane(spatialReference.forward, Vector3.up);
            spatialRotation = Quaternion.LookRotation(facing.sqrMagnitude > 0.001f ? facing : Vector3.forward);
            if (canvasRect != null)
            {
                canvasRect.GetComponent<Canvas>().worldCamera = view;
                handCard.GetComponent<Canvas>().worldCamera = view;
                SetLayout(spatial);
                return;
            }

            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            canvasRect = NewCanvas("Duel HUD");
            CreateVictoryIllustration();
            CreateBossPanel();
            CreateGuide();
            CreateVitalityPanel();
            CreateTargetingPanel();
            CreateCooldownPanel();
            CreateAction();
            notice = Panel("Duel event", canvasRect, 570, 80);
            noticeText = Label("Message", notice, "", 23, Paper, 542, 70, 0, 0);
            notice.gameObject.SetActive(false);

            handCard = NewCanvas("Casting hand");
            RectTransform card = Panel("Casting feedback", handCard, 186, 42);
            handLabel = Label("Feedback", card, "Drawing rune", 23, Mint, 166, 38, 0, 0);
            handCard.gameObject.SetActive(false);

            var strokeObject = new GameObject("Rune ink");
            strokeObject.transform.SetParent(transform, false);
            stroke = strokeObject.AddComponent<LineRenderer>();
            stroke.useWorldSpace = true;
            stroke.widthMultiplier = 0.0064f;
            stroke.numCapVertices = 4;
            stroke.numCornerVertices = 3;
            stroke.shadowCastingMode = ShadowCastingMode.Off;
            stroke.receiveShadows = false;
            Shader inkShader = Shader.Find("Sprites/Default");
            if (inkShader != null)
            {
                strokeMaterial = new Material(inkShader);
                stroke.sharedMaterial = strokeMaterial;
            }

            stroke.enabled = false;
            SetLayout(false);
        }

        public void Render(int bossHp, int playerHearts, bool wardActive, string focusLabel,
            string spellLabel, string status, bool showGuide, string actionLabel, bool xrInput)
        {
            if (xrInput != spatial)
                SetLayout(xrInput);

            bossHp = Mathf.Clamp(bossHp, 0, RuneveilDuel.MaxBossHealth);
            if (currentBossHp != bossHp)
            {
                currentBossHp = bossHp;
                bossHpText.text = $"{bossHp} / {RuneveilDuel.MaxBossHealth}";
                bossFill.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,
                    BossBarWidth * (bossHp / (float)RuneveilDuel.MaxBossHealth));
            }

            SetPlayerHealth(playerHearts);
#if RUNEVEIL_ANDROID_XR
            if (spatial && !playerCanvasStereoPlaced && view.stereoEnabled)
                PositionSpatialHealth();
#endif

            wardText.text = wardActive ? "WARD READY" : "WARD EMPTY";
            wardText.color = wardActive ? Mint : Muted;
            focusText.text = string.IsNullOrEmpty(focusLabel) ? "—" : focusLabel;
            spellText.text = string.IsNullOrEmpty(spellLabel) ? "—" : spellLabel;
            guide.gameObject.SetActive(showGuide);
            if (currentAction != actionLabel)
            {
                currentAction = actionLabel;
                action.gameObject.SetActive(!string.IsNullOrEmpty(actionLabel));
                actionText.text = string.IsNullOrEmpty(actionLabel) ? "" : $"{actionLabel}  ›";
            }
            notice.gameObject.SetActive(!string.IsNullOrEmpty(status));
            noticeText.text = status ?? "";
        }

        public void SetVictoryIllustration(bool won, float deltaTime)
        {
            if (victoryIllustration == null)
                return;

            if (!won)
            {
                if (!victoryIllustration.gameObject.activeSelf)
                    return;

                victoryIllustration.gameObject.SetActive(false);
                victoryFadeElapsed = 0f;
                victoryIllustration.alpha = 0f;
                return;
            }

            if (!victoryIllustration.gameObject.activeSelf)
                victoryIllustration.gameObject.SetActive(true);
            if (victoryFadeElapsed >= VictoryFadeSeconds)
                return;

            victoryFadeElapsed = Mathf.Min(VictoryFadeSeconds, victoryFadeElapsed + Mathf.Clamp(deltaTime, 0f, 0.1f));
            victoryIllustration.alpha = Mathf.SmoothStep(0f, 1f, victoryFadeElapsed / VictoryFadeSeconds);
        }

        public void SetControlHint(string hint)
        {
            if (controlHint == hint)
                return;

            controlHint = hint;
            if (guideControls != null)
                RefreshControls();
        }

        public bool ActionHit(Ray ray) => ActionHit(ray, out _);

        public bool ActionHit(Ray ray, out float distance)
        {
            distance = 0f;
            if (action == null || !action.gameObject.activeInHierarchy)
                return false;

            if (!spatial)
                PositionDesktopHud();

            var plane = new Plane(action.forward, action.position);
            if (!plane.Raycast(ray, out distance))
                return false;

            Vector3 hit = action.InverseTransformPoint(ray.GetPoint(distance));
            Rect target = action.rect;
            Vector2 hitPadding = new Vector2(10, spatial ? 22 : 10);
            target.min -= hitPadding;
            target.max += hitPadding;
            return target.Contains(new Vector2(hit.x, hit.y));
        }

        public void SetActionFocus(Ray? pointingRay)
        {
            bool focused = pointingRay.HasValue && ActionHit(pointingRay.Value);
            if (focused == actionFocused)
                return;

            actionFocused = focused;
            actionFill.color = focused ? new Color32(255, 229, 177, 255) : Gold;
        }

        public void ShowStroke(IReadOnlyList<Vector3> points, Color color, float opacity = 1f)
        {
            if (stroke == null)
                return;

            int count = points?.Count ?? 0;
            stroke.enabled = count > 1 && opacity > 0f;
            inkBeingDrawn = stroke.enabled && opacity >= 1f;
            if (!stroke.enabled)
            {
                stroke.positionCount = 0;
                return;
            }

            color.a = Mathf.Clamp01(opacity);
            stroke.startColor = color;
            stroke.endColor = color;
            stroke.positionCount = count;
            for (int i = 0; i < count; i++)
                stroke.SetPosition(i, points[i]);
        }

        /// <summary>Live pinch meter for tuning on the headset. Shown only in the spatial layout.</summary>
        public void SetPinchMeter(bool visible, RuneveilPinchDetector left, RuneveilPinchDetector right,
            RuneveilPinchSettings settings)
        {
            if (canvasRect == null)
                return;

            if (!visible || !spatial)
            {
                if (pinchMeter != null && pinchMeter.gameObject.activeSelf)
                    pinchMeter.gameObject.SetActive(false);
                return;
            }

            if (pinchMeter == null)
                CreatePinchMeter();
            if (!pinchMeter.gameObject.activeSelf)
                pinchMeter.gameObject.SetActive(true);
            UpdatePinchRow(pinchRows[0], "L", left, settings);
            UpdatePinchRow(pinchRows[1], "R", right, settings);
        }

        private void CreatePinchMeter()
        {
            pinchMeter = Panel("Pinch meter", canvasRect, 358, 101);
            pinchMeter.anchoredPosition = new Vector2(422, -405);
            pinchMeter.localScale = Vector3.one * 0.9f;
            for (int i = 0; i < pinchRows.Length; i++)
            {
                float y = i == 0 ? 21 : -21;
                var row = new PinchRow();
                row.Name = Label("Hand", pinchMeter, "", 19, Muted, 40, 34, -155, y, TextAnchor.MiddleCenter, true);
                ImageBox("Track", pinchMeter, PinchBarWidth, 14, PinchBarLeft + PinchBarWidth * 0.5f, y, Tile);
                row.FillImage = ImageBox("Strength", pinchMeter, PinchBarWidth, 14, PinchBarLeft, y, Muted);
                row.Fill = row.FillImage.rectTransform;
                row.Fill.pivot = new Vector2(0, 0.5f);
                row.Fill.anchoredPosition = new Vector2(PinchBarLeft, y);
                row.ReleaseMark = ImageBox("Release threshold", pinchMeter, 3, 24, 0, y, Edge).rectTransform;
                row.StartMark = ImageBox("Start threshold", pinchMeter, 3, 24, 0, y, Gold).rectTransform;
                row.Detail = Label("Distance", pinchMeter, "", 18, Paper, 110, 34, 118, y, TextAnchor.MiddleRight);
                pinchRows[i] = row;
            }
        }

        private static void UpdatePinchRow(PinchRow row, string hand, RuneveilPinchDetector pinch,
            RuneveilPinchSettings settings)
        {
            float strength = pinch != null ? Mathf.Clamp01(pinch.Strength) : 0f;
            row.Fill.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, PinchBarWidth * strength);
            float y = row.Fill.anchoredPosition.y;
            row.StartMark.anchoredPosition = new Vector2(PinchBarLeft + PinchBarWidth * settings.startStrength, y);
            row.ReleaseMark.anchoredPosition = new Vector2(PinchBarLeft + PinchBarWidth * settings.releaseStrength, y);
            row.StartMark.gameObject.SetActive(settings.useStrength);
            row.ReleaseMark.gameObject.SetActive(settings.useStrength);

            bool tracked = pinch != null && pinch.Tracked;
            Color state = !tracked ? Edge : pinch.InGrace ? Gold : pinch.Pinching ? Mint : Muted;
            row.Name.text = hand;
            row.Name.color = state;
            row.FillImage.color = state;
            if (!tracked)
            {
                row.Detail.text = "no hand";
                return;
            }
            string distance = float.IsInfinity(pinch.Distance) ? "--" : $"{pinch.Distance * 100f:0.0}cm";
            row.Detail.text = pinch.SystemPinch ? distance + " •" : distance;
        }

        /// <summary>Text shown on the card under the drawing hand.</summary>
        public void SetHandLabel(string text, Color color)
        {
            if (handLabel == null) return;
            if (handLabel.text != text) handLabel.text = text;
            handLabel.fontSize = text.Length > 12 ? 18 : 23;
            handLabel.color = color;
        }

        /// <summary>魔法ごとのクールタイムを、模様に重ねた影の高さと残り秒数で示す。</summary>
        public void SetCooldown(Spell spell, float remaining, float total)
        {
            if (cooldowns == null)
                return;

            int index = (int)spell;
            int tenths = Mathf.CeilToInt(Mathf.Max(0f, remaining) * 10f);
            if (cooldownTenths[index] == tenths)
                return;

            cooldownTenths[index] = tenths;
            float ratio = total > 0f ? Mathf.Clamp01(remaining / total) : 0f;
            cooldownShades[index].SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, CooldownTileHeight * ratio);
            cooldownTimes[index].text = tenths > 0 ? (tenths / 10f).ToString("0.0") : "";
        }

        public void SetHand(Vector3? worldPosition)
        {
            handPosition = worldPosition;
        }

        private void LateUpdate()
        {
            if (canvasRect == null || view == null)
                return;

            if (!spatial)
                PositionDesktopHud();

            Vector3 local = handPosition.HasValue
                ? view.transform.InverseTransformPoint(handPosition.Value)
                : Vector3.zero;
            bool showHand = spatial && local.z > 0.16f && inkBeingDrawn;
            handCard.gameObject.SetActive(showHand);
            if (!showHand)
                return;

            local.y -= 0.055f;
            handCard.SetPositionAndRotation(view.transform.TransformPoint(local), view.transform.rotation);
            handCard.localScale = Vector3.one * Mathf.Clamp(local.z * 0.0017f, 0.00056f, 0.00095f);
        }

        private void OnDestroy()
        {
            if (strokeMaterial != null)
                Destroy(strokeMaterial);
        }

        private void SetLayout(bool xrInput)
        {
#if RUNEVEIL_ANDROID_XR
            bool layoutChanged = spatial != xrInput;
#endif
            spatial = xrInput;
#if RUNEVEIL_ANDROID_XR
            if (layoutChanged && currentPlayerHp >= 0 && Debug.isDebugBuild)
                Debug.Log($"[RuneveilHUD] playerHP={currentPlayerHp}/{RuneveilDuel.MaxHearts} spatial={spatial}");
#endif
            RefreshControls();
            Vector3 panelScale = Vector3.one * (spatial ? 0.9f : 1f);
            foreach (RectTransform panel in new[] { boss, guide, vitality, targeting, cooldowns, action, notice })
                panel.localScale = panelScale;

#if RUNEVEIL_ANDROID_XR
            if (spatial)
            {
                playerCanvas ??= NewCanvas("Player HUD");
                playerCanvas.SetParent(view.transform, false);
                var canvas = playerCanvas.GetComponent<Canvas>();
                canvas.worldCamera = view;
                canvas.sortingOrder = 1;
                vitality.SetParent(playerCanvas, false);
                vitality.localScale = Vector3.one;
                PositionSpatialHealth();
            }
            else
            {
                vitality.SetParent(canvasRect, false);
                playerCanvasStereoPlaced = false;
            }
#endif
            if (!spatial)
            {
                desktopAspect = 0f;
                PositionDesktopHud();
                return;
            }

            canvasRect.SetPositionAndRotation(spatialOrigin + spatialRotation * (Vector3.forward * PanelDistance),
                spatialRotation);
            canvasRect.localScale = Vector3.one * SpatialScale;
            // Keep panels inside the central binocular view of Meta VR Glasses.
            boss.anchoredPosition = new Vector2(387, 490);
            guide.anchoredPosition = new Vector2(-409, -21);
#if !RUNEVEIL_ANDROID_XR
            vitality.anchoredPosition = new Vector2(-422, -518);
#endif
            targeting.anchoredPosition = new Vector2(422, -518);
            cooldowns.anchoredPosition = new Vector2(0, -518);
            action.anchoredPosition = new Vector2(-409, -254);
            notice.anchoredPosition = new Vector2(0, -390);
        }

        private void PositionDesktopHud()
        {
            Transform eye = view.transform;
            Vector3 position = eye.position + eye.forward * PanelDistance;
            if (canvasRect.position != position || canvasRect.rotation != eye.rotation)
                canvasRect.SetPositionAndRotation(position, eye.rotation);

            if (Mathf.Approximately(desktopAspect, view.aspect) &&
                Mathf.Approximately(desktopFieldOfView, view.fieldOfView))
                return;

            desktopAspect = view.aspect;
            desktopFieldOfView = view.fieldOfView;
            float height = 2f * Mathf.Tan(desktopFieldOfView * 0.5f * Mathf.Deg2Rad) * PanelDistance;
            float halfWidth = 475f * desktopAspect;
            canvasRect.localScale = Vector3.one * (height / 950f);
            float guideX = -Mathf.Max(230, halfWidth - 245);
            float statusX = Mathf.Max(203, halfWidth - 203);
            boss.anchoredPosition = new Vector2(0, 401);
            guide.anchoredPosition = new Vector2(guideX, 10);
            vitality.anchoredPosition = new Vector2(-statusX, -385);
            targeting.anchoredPosition = new Vector2(statusX, -385);
            cooldowns.anchoredPosition = new Vector2(0, -385);
            action.anchoredPosition = new Vector2(guideX, -241);
            notice.anchoredPosition = new Vector2(0, -280);
        }

        private void RefreshControls()
        {
#if RUNEVEIL_ANDROID_XR
            const string xrControls = "Pinch to select. Pinch and draw to cast.\nAim with your eyes, or turn when using Head aim.";
#else
            const string xrControls = "Pinch to draw. Look at the glow. Release.\nPinch to select. Head aim is for menus only.";
#endif
            guideControls.text = string.IsNullOrEmpty(controlHint)
                ? (spatial
                    ? xrControls
                    : "Drag to draw and release to cast.\nRight-click to lock or release your aim.")
                : controlHint;
        }

        private void CreateBossPanel()
        {
            boss = Panel("Boss health", canvasRect, 468, 91);
            Label("Boss name", boss, "Corrupted Muse", 24, Paper, 290, 36, -65, 16, TextAnchor.MiddleLeft);
            bossHpText = Label("Health", boss, "", 21, Gold, 124, 36, 146, 16, TextAnchor.MiddleRight);
            ImageBox("Health track", boss, 420, 16, 0, -19, Edge);
            ImageBox("Health track interior", boss, BossBarWidth, 12, 0, -19, Tile);
            bossFill = ImageBox("Health remaining", boss, BossBarWidth, 12, -BossBarWidth * 0.5f, -19, Gold).rectTransform;
            bossFill.pivot = new Vector2(0, 0.5f);
            bossFill.anchoredPosition = new Vector2(-BossBarWidth * 0.5f, -19);
        }

        private void CreateGuide()
        {
            guide = Panel("Practice and spellbook", canvasRect, 440, 396);
            Label("Title", guide, "Save Muse!", 40, Paper, 274, 52, -60, 154, TextAnchor.MiddleLeft, true);
            Label("Practice", guide, "PRACTICE", 17, Gold, 144, 35, 126, 155, TextAnchor.MiddleRight, true);
            ImageBox("Title divider", guide, 392, 1, 0, 121, Edge);
            guideControls = Label("How to cast", guide, "", 20, Paper, 392, 67, 0, 81, TextAnchor.MiddleLeft);
            CreateGlyph(Spell.Fire, "Fireball", new Color32(255, 153, 125, 255), -132, 4);
            CreateGlyph(Spell.Lightning, "Lightning", new Color32(255, 213, 106, 255), 0, 4);
            CreateGlyph(Spell.Ice, "Ice spear", new Color32(163, 228, 255, 255), 132, 4);
            CreateGlyph(Spell.Rock, "Stone shot", new Color32(228, 185, 154, 255), -132, -78);
            CreateGlyph(Spell.Wind, "Wind blade", new Color32(207, 182, 255, 255), 0, -78);
            CreateGlyph(Spell.Barrier, "Ward", Mint, 132, -78);
            Label("Combat tip", guide, "Hold aim on the glow for extra damage.\n" +
                "Fist raised? Lightning at a weak point stops it.\n" +
                "Raise Ward just before the strike lands.",
                18, Muted, 392, 65, 0, -153, TextAnchor.MiddleLeft);
        }

        private void CreateCooldownPanel()
        {
            cooldowns = Panel("Spell cooldowns", canvasRect, 516, 90);
            CreateCooldownTile(Spell.Fire, "Fireball", new Color32(255, 153, 125, 255), -210);
            CreateCooldownTile(Spell.Lightning, "Lightning", new Color32(255, 213, 106, 255), -126);
            CreateCooldownTile(Spell.Ice, "Ice spear", new Color32(163, 228, 255, 255), -42);
            CreateCooldownTile(Spell.Rock, "Stone shot", new Color32(228, 185, 154, 255), 42);
            CreateCooldownTile(Spell.Wind, "Wind blade", new Color32(207, 182, 255, 255), 126);
            CreateCooldownTile(Spell.Barrier, "Ward", Mint, 210);
        }

        private void CreateCooldownTile(Spell spell, string name, Color color, float x)
        {
            RectTransform tile = ImageBox(name + " cooldown", cooldowns, 80, CooldownTileHeight, x, 0, Tile).rectTransform;
            RectTransform path = RectAt(name + " glyph", tile, 44, 44, 0, 9);
            path.gameObject.AddComponent<CanvasRenderer>();
            var graphic = path.gameObject.AddComponent<RuneveilGlyphGraphic>();
            graphic.raycastTarget = false;
            graphic.SetGlyph(RuneRecognizer.GetGlyph(spell), color);
            Label(name, tile, name, 14, Paper, 78, 22, 0, -23);

            // 上から下へ縮む影で、残りのクールタイムを示す
            RectTransform shade = ImageBox("Recharging", tile, 80, 0, 0, CooldownTileHeight * 0.5f,
                new Color32(20, 14, 26, 210)).rectTransform;
            shade.pivot = new Vector2(0.5f, 1f);
            shade.anchoredPosition = new Vector2(0, CooldownTileHeight * 0.5f);
            cooldownShades[(int)spell] = shade;
            cooldownTimes[(int)spell] = Label("Seconds left", tile, "", 22, Paper, 78, 30, 0, 9, TextAnchor.MiddleCenter, true);
        }

        private void CreateGlyph(Spell spell, string name, Color color, float x, float y)
        {
            RectTransform tile = ImageBox(name + " tile", guide, 124, 74, x, y, Tile).rectTransform;
            RectTransform path = RectAt(name + " glyph", tile, 54, 54, 0, 11);
            path.gameObject.AddComponent<CanvasRenderer>();
            var graphic = path.gameObject.AddComponent<RuneveilGlyphGraphic>();
            graphic.raycastTarget = false;
            graphic.SetGlyph(RuneRecognizer.GetGlyph(spell), color);
            Label(name, tile, name, 18, Paper, 122, 25, 0, -23);
        }

        private void CreateVitalityPanel()
        {
            vitality = Panel("Life and ward", canvasRect, 290, 100);
            Label("Life", vitality, "PLAYER LIFE", 22, Paper, 172, 31, -44, 30, TextAnchor.MiddleLeft, true);
            playerHpText = Label("Player health", vitality, "", 24, Paper, 97, 32, 82, 30, TextAnchor.MiddleRight, true);
            ImageBox("Player health track", vitality, LifeBarWidth + 4, 21, 0, 1, Edge);
            ImageBox("Player health empty", vitality, LifeBarWidth, 17, 0, 1, Tile);
            playerHpFill = ImageBox("Player health remaining", vitality, LifeBarWidth, 17, 0, 1,
                new Color32(255, 157, 153, 255)).rectTransform;
            playerHpFill.pivot = new Vector2(0f, 0.5f);
            playerHpFill.anchoredPosition = new Vector2(-LifeBarWidth * 0.5f, 1);
            wardText = Label("Ward", vitality, "WARD EMPTY", 19, Muted, LifeBarWidth, 27, 0, -28,
                TextAnchor.MiddleLeft, true);
            // Populate immediately, even before the first gameplay update.
            playerHpText.text = $"{RuneveilDuel.MaxHearts} / {RuneveilDuel.MaxHearts}";
        }

        private void SetPlayerHealth(int health)
        {
            health = Mathf.Clamp(health, 0, RuneveilDuel.MaxHearts);
            if (health == currentPlayerHp) return;
            currentPlayerHp = health;
            playerHpText.text = $"{health} / {RuneveilDuel.MaxHearts}";
            playerHpFill.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, LifeBarWidth * health / (float)RuneveilDuel.MaxHearts);
#if RUNEVEIL_ANDROID_XR
            if (Debug.isDebugBuild)
                Debug.Log($"[RuneveilHUD] playerHP={health}/{RuneveilDuel.MaxHearts} spatial={spatial}");
#endif
        }

#if RUNEVEIL_ANDROID_XR
        private void PositionSpatialHealth()
        {
            const float depth = 1.5f;
            // Conservative 44 x 27 degree fallback until both render eyes are available.
            Rect visible = Rect.MinMaxRect(-0.60f, -0.36f, 0.60f, 0.36f);
            if (view.stereoEnabled)
            {
                Rect left = EyeHudBounds(Camera.MonoOrStereoscopicEye.Left, depth);
                Rect right = EyeHudBounds(Camera.MonoOrStereoscopicEye.Right, depth);
                Rect common = Rect.MinMaxRect(Mathf.Max(left.xMin, right.xMin), Mathf.Max(left.yMin, right.yMin),
                    Mathf.Min(left.xMax, right.xMax), Mathf.Min(left.yMax, right.yMax));
                if (common.width > 0.05f && common.height > 0.05f)
                {
                    visible = common;
                    playerCanvasStereoPlaced = true;
                }
            }

            float scale = Mathf.Min(SpatialScale, Mathf.Min(visible.width * 0.40f / vitality.rect.width,
                visible.height * 0.19f / vitality.rect.height));
            Vector2 extent = vitality.rect.size * (0.5f * scale);
            // Keep the whole panel in the lower-left binocular quadrant, below the
            // spell guide and Start button, with room between its edges and the inset.
            float x = visible.center.x - (visible.width * 0.5f - extent.x) * 0.86f;
            float y = visible.center.y - (visible.height * 0.5f - extent.y) * 0.88f;
            playerCanvas.localPosition = new Vector3(x, y, depth);
            playerCanvas.localRotation = Quaternion.identity;
            playerCanvas.localScale = Vector3.one * scale;
            vitality.anchoredPosition = Vector2.zero;
        }

        // Intersect an inset rectangle from each eye with the HUD depth plane. Taking the
        // inner edges keeps the panel away from the optical border even with canted eyes.
        private Rect EyeHudBounds(Camera.MonoOrStereoscopicEye eye, float depth)
        {
            Vector2 At(float x, float y)
            {
                Ray ray = view.ViewportPointToRay(new Vector3(x, y), eye);
                Vector3 origin = view.transform.InverseTransformPoint(ray.origin);
                Vector3 direction = view.transform.InverseTransformDirection(ray.direction);
                if (direction.z < 0.01f) return Vector2.zero;
                return origin + direction * ((depth - origin.z) / direction.z);
            }
            Vector2 bl = At(0.13f, 0.14f), br = At(0.87f, 0.14f);
            Vector2 tl = At(0.13f, 0.86f), tr = At(0.87f, 0.86f);
            return Rect.MinMaxRect(Mathf.Max(bl.x, tl.x), Mathf.Max(bl.y, br.y),
                Mathf.Min(br.x, tr.x), Mathf.Min(tl.y, tr.y));
        }
#endif

        private void CreateTargetingPanel()
        {
            targeting = Panel("Focus and spell", canvasRect, 358, 101);
            Label("Focus caption", targeting, "FOCUS", 17, Muted, 104, 35, -105, 18, TextAnchor.MiddleLeft, true);
            Label("Last cast caption", targeting, "LAST CAST", 17, Muted, 110, 35, -102, -20, TextAnchor.MiddleLeft, true);
            focusText = Label("Focus name", targeting, "", 22, Mint, 212, 35, 55, 18, TextAnchor.MiddleLeft);
            spellText = Label("Last cast", targeting, "", 22, Paper, 212, 35, 55, -20, TextAnchor.MiddleLeft);
        }

        private void CreateAction()
        {
            action = RectAt("Start or rematch", canvasRect, 440, 77, 0, 0);
            actionFill = ImageBox("Button face", action, 440, 77, 0, 0, Gold);
            ImageBox("Button bottom edge", action, 440, 4, 0, -36, new Color32(203, 142, 88, 255));
            actionText = Label("Button label", action, "", 27, Ink, 406, 60, 0, 2, TextAnchor.MiddleCenter, true);
            action.gameObject.SetActive(false);
        }

        private void CreateVictoryIllustration()
        {
            Texture2D texture = Resources.Load<Texture2D>("Runeveil/MuseRestored");
            if (texture == null)
                return;

            const float maxWidth = 680f;
            const float maxHeight = 532f;
            float aspect = texture.width / (float)texture.height;
            float width = Mathf.Min(maxWidth, maxHeight * aspect);
            float height = width / aspect;
            RectTransform portrait = Panel("Restored Muse illustration", canvasRect, width + 8f, height + 8f);
            portrait.anchoredPosition = new Vector2(0f, 80f);
            victoryIllustration = portrait.gameObject.AddComponent<CanvasGroup>();
            victoryIllustration.interactable = false;
            victoryIllustration.blocksRaycasts = false;
            victoryIllustration.alpha = 0f;

            RawImage artwork = RectAt("Muse artwork", portrait, width, height, 0f, 0f).gameObject.AddComponent<RawImage>();
            artwork.texture = texture;
            artwork.raycastTarget = false;
            portrait.gameObject.SetActive(false);
        }

        private RectTransform NewCanvas(string name)
        {
            RectTransform rect = RectAt(name, transform, 2200, 1100, 0, 0);
            Canvas canvas = rect.gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = view;
            canvas.additionalShaderChannels = AdditionalCanvasShaderChannels.None;
            return rect;
        }

        private static RectTransform Panel(string name, Transform parent, float width, float height)
        {
            RectTransform rect = RectAt(name, parent, width, height, 0, 0);
            ImageBox("Frame", rect, width, height, 0, 0, Edge);
            ImageBox("Surface", rect, width - 4, height - 4, 0, 0, Ink);
            return rect;
        }

        private static RectTransform RectAt(string name, Transform parent, float width, float height, float x, float y)
        {
            var item = new GameObject(name, typeof(RectTransform));
            var rect = (RectTransform)item.transform;
            rect.SetParent(parent, false);
            rect.sizeDelta = new Vector2(width, height);
            rect.anchoredPosition = new Vector2(x, y);
            return rect;
        }

        private static Image ImageBox(string name, Transform parent, float width, float height, float x, float y, Color color)
        {
            var image = RectAt(name, parent, width, height, x, y).gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private Text Label(string name, Transform parent, string value, int size, Color color, float width, float height,
            float x, float y, TextAnchor alignment = TextAnchor.MiddleCenter, bool bold = false)
        {
            var label = RectAt(name, parent, width, height, x, y).gameObject.AddComponent<Text>();
            label.font = font;
            label.fontSize = size;
            label.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            label.alignment = alignment;
            label.color = color;
            label.text = value;
            label.raycastTarget = false;
            return label;
        }
    }

    internal sealed class RuneveilGlyphGraphic : Graphic
    {
        private IReadOnlyList<Vector2> glyph;

        public void SetGlyph(IReadOnlyList<Vector2> points, Color tint)
        {
            glyph = points;
            color = tint;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (glyph == null || glyph.Count < 2)
                return;

            const float size = 38f;
            Color32 tint = color;
            for (int i = 1; i < glyph.Count; i++)
            {
                Vector2 start = glyph[i - 1] * size;
                Vector2 end = glyph[i] * size;
                Vector2 direction = (end - start).normalized;
                Vector2 normal = new Vector2(-direction.y, direction.x) * 2f;
                Vector2 overlap = direction * 0.5f;
                AddQuad(mesh, start - overlap - normal, start - overlap + normal,
                    end + overlap + normal, end + overlap - normal, tint);
            }

            Vector2 first = glyph[0] * size;
            AddQuad(mesh, first + Vector2.left * 3.6f, first + Vector2.up * 3.6f,
                first + Vector2.right * 3.6f, first + Vector2.down * 3.6f, new Color32(255, 247, 221, 255));
        }

        private static void AddQuad(VertexHelper mesh, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color32 tint)
        {
            int first = mesh.currentVertCount;
            Vector2 uv = Vector2.one * 0.5f;
            mesh.AddVert(a, tint, uv);
            mesh.AddVert(b, tint, uv);
            mesh.AddVert(c, tint, uv);
            mesh.AddVert(d, tint, uv);
            mesh.AddTriangle(first, first + 1, first + 2);
            mesh.AddTriangle(first, first + 2, first + 3);
        }
    }
}
