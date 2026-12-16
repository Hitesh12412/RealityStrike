using System;
using RealityStrike.Domain;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static RealityStrike.Presentation.ScreenUI;

namespace RealityStrike.Presentation
{
    // The transparent input surface sits below all real buttons.
    public sealed class TrainingHud : MonoBehaviour, IPointerDownHandler
    {
        Action<Vector2> shot;
        public void OnPointerDown(PointerEventData e)
        {
            if (e.button == PointerEventData.InputButton.Left) shot?.Invoke(e.position);
        }

        const int MaxIndicators = 6;
        RectTransform hud, overlay, card, reticle, lifetime, hitmarker, damageVignette;
        RectTransform indicatorLayer;
        RectTransform[] edgeArrows;
        RectTransform[] targetDiamonds;
        Text health, points, clock, energy, reloadText, prompt, mode, heading, message, model, aimLabel, waveLabel, emptyCallout;
        public void Model(string title) => model.text = title + "    >";
        Button primary, secondary, quit, recenter, torch;
        RectTransform pauseTools;
        Text flickLabel, soundLabel;
        PanelShape healthFill, reloadFill, remaining, promptBg, aimRing, aimCore, reticleRing, reticleDot, torchRing, waveBg;
        Text torchLabel;
        PanelShape[] ammoSegments;
        PanelShape[] damageEdges;
        PanelShape[] hitTicks;
        int lastHealth = -1, lastAmmo = -1, lastReserve = -1, lastScore = -1, lastTime = -1;
        float promptUntil, hitUntil, damageUntil;

        // Crisp procedural chevron triangle pointing UP (+Y) in UI space.
        [RequireComponent(typeof(CanvasRenderer))]
        sealed class ArrowShape : MaskableGraphic
        {
            protected override void OnPopulateMesh(VertexHelper vh)
            {
                vh.Clear();
                var r = rectTransform.rect;
                float hw = r.width * .5f;
                float hh = r.height * .5f;
                var c = (Color32)color;
                vh.AddVert(new Vector3(0f, hh, 0f), c, Vector2.zero);
                vh.AddVert(new Vector3(hw, -hh, 0f), c, Vector2.zero);
                vh.AddVert(new Vector3(-hw, -hh, 0f), c, Vector2.zero);
                vh.AddTriangle(0, 1, 2);
            }
        }

        public void Build(RectTransform safe, Font body, Font title, TrainingController game)
        {
            var ui = new ScreenUI(body, title);
            shot = game.Fire;
            hud = Fill(safe, "Round");
            var glass = new Color32(9, 15, 22, 132);
            var rim = new Color32(246, 249, 255, 202);
            var hp = Panel(hud, "Health", TL, 142, -54, 218, 60, glass, 4).transform;
            Panel(hp, "Cross", Left, 32, 7, 22, 8, Cyan);
            Panel(hp, "Cross", Left, 32, 7, 8, 22, Cyan);
            health = ui.Label(hp, "100", Left, 79, 6, 66, 43, 29, Color.white);
            mode = ui.Label(hp, "CAMERA", Left, 162, 6, 98, 40, 16, IceText);
            Panel(hp, "Track", Left, 109, -20, 188, 4, new Color32(54, 75, 90, 255));
            healthFill = Panel(hp, "Health bar", Left, 15, -20, 188, 4, Cyan);
            healthFill.rectTransform.pivot = Left;

            clock = ui.Label(Panel(hud, "Timer", Top, 0, -51, 128, 54, glass, 4).transform,
                "03:00", Middle, 0, 0, 120, 48, 32, Color.white);
            waveBg = Panel(hud, "Wave", Top, 0, -99, 108, 30, glass, 3);
            waveLabel = ui.Label(waveBg.transform, "WAVE 1", Middle, 0, 0, 104, 26, 17, Color.white);
            waveBg.gameObject.SetActive(false);

            var score = Panel(hud, "Score", TR, -183, -51, 150, 54, glass, 4).transform;
            ui.Label(score, "PTS", Left, 31, 0, 46, 44, 17, IceText);
            points = ui.Label(score, "0", Left, 96, 0, 88, 50, 29, Color.white);
            var pause = Panel(hud, "Pause", TR, -61, -51, 58, 58, glass, 0, 30);
            Clickable(pause, game.Pause);
            Panel(pause.transform, "Rim", Middle, 0, 0, 58, 58, rim, 0, 2);
            Panel(pause.transform, "Bar", Middle, -6, 0, 5, 20, Color.white);
            Panel(pause.transform, "Bar", Middle, 6, 0, 5, 20, Color.white);

            model = ui.Button(hud, "Swap", BL, 141, 178, 216, 48, glass, IceText, game.Swap, 19)
                .GetComponentInChildren<Text>();
            var reload = Panel(hud, "Reload", BL, 141, 89, 216, 108, glass, 5);
            Clickable(reload, game.Reload);
            energy = ui.Label(reload.transform, "30  /  90", Middle, 0, 21, 210, 48, 31, Color.white);
            reloadText = ui.Label(reload.transform, "RELOAD", Middle, 0, -12, 205, 28, 17, IceText);
            ammoSegments = new PanelShape[30];
            for (int i = 0; i < 30; i++)
                ammoSegments[i] = Panel(reload.transform, "Seg", Left, 16f + i * 6.35f, -35, 4f, 9, Color.white);
            reloadFill = Panel(reload.transform, "Charge", Left, 14, -36, 188, 5, Cyan);
            reloadFill.rectTransform.pivot = Left;

            // Translucent touch surfaces leave the camera visible under each thumb.
            var aim = Panel(hud, "Aim", BL, 128, 299, 132, 132, glass, 0, 66);
            Clickable(aim, game.ToggleAim);
            aimRing = Panel(aim.transform, "Edge", Middle, 0, 0, 132, 132, rim, 0, 2.5f);
            aimCore = Panel(aim.transform, "Inner", Middle, 0, 0, 124, 124, Color.clear, 0, 62);
            aimLabel = ui.Label(aim.transform, "AIM", Middle, 0, 0, 88, 48, 21, IceText);

            var fire = Panel(hud, "Fire", BR, -134, 147, 156, 156, glass, 0, 78);
            var holdFire = fire.gameObject.AddComponent<HoldFire>();
            holdFire.Controller = game;
            Clickable(fire, () => { if (!holdFire.ConsumedDownRecently) game.FireCenter(); });
            Panel(fire.transform, "Edge", Middle, 0, 0, 156, 156, rim, 0, 3);
            ui.Label(fire.transform, "FIRE", Middle, 0, 0, 106, 60, 23, Color.white);
            recenter = ui.Button(hud, "RE-CENTER", TR, -115, -116, 164, 46, glass, IceText, game.RecenterView, 17);
            recenter.gameObject.SetActive(false);
            var torchBg = Panel(hud, "Torch", BR, -134, 295, 74, 74, glass, 0, 38);
            torchRing = Panel(torchBg.transform, "Edge", Middle, 0, 0, 74, 74, rim, 0, 2);
            torchLabel = ui.Label(torchBg.transform, "LIGHT", Middle, 0, 0, 60, 30, 14, IceText);
            torch = Clickable(torchBg, game.ToggleTorch);
            promptBg = Panel(hud, "Message", Bottom, 0, 37, 444, 38, glass, 3);
            prompt = ui.Label(promptBg.transform, "", Middle, 0, 0, 428, 34, 18, IceText);
            promptBg.gameObject.SetActive(false);

            // Empty-magazine warning floating near center reticle (matches frame f_03 of reference video!)
            emptyCallout = ui.Label(hud, "RELOAD", Middle, 0, -68, 220, 40, 26, Red, true);
            emptyCallout.gameObject.SetActive(false);

            // Non-raycast off-screen directional red arrows + overhead target diamonds
            indicatorLayer = Fill(transform.parent, "Target indicators");
            indicatorLayer.SetSiblingIndex(Mathf.Min(1, transform.parent.childCount - 1));
            edgeArrows = new RectTransform[MaxIndicators];
            targetDiamonds = new RectTransform[MaxIndicators];
            for (int i = 0; i < MaxIndicators; i++)
            {
                var arr = Rect(indicatorLayer, "OffscreenArrow_" + i, Middle, 0, 0, 40, 42);
                var backing = arr.gameObject.AddComponent<ArrowShape>();
                backing.color = new Color32(14, 18, 24, 210);
                backing.raycastTarget = false;
                var inner = Rect(arr, "Tip", Middle, 0, -1, 30, 32);
                var shape = inner.gameObject.AddComponent<ArrowShape>();
                shape.color = new Color32(255, 52, 42, 255);
                shape.raycastTarget = false;
                arr.gameObject.SetActive(false);
                edgeArrows[i] = arr;

                var dia = Rect(indicatorLayer, "OverheadPin_" + i, Middle, 0, 0, 22, 20);
                var dShape = dia.gameObject.AddComponent<ArrowShape>();
                dShape.color = new Color32(255, 52, 42, 245);
                dShape.raycastTarget = false;
                dia.localRotation = Quaternion.Euler(0f, 0f, 180f);
                dia.gameObject.SetActive(false);
                targetDiamonds[i] = dia;
            }

            // Screen-edge damage vignette (non-raycast)
            damageVignette = Fill(transform.parent, "Damage vignette");
            damageVignette.SetAsFirstSibling();
            damageEdges = new[]
            {
                Panel(damageVignette, "TopEdge", Top, 0, -28, 3200, 72, new Color(1, .16f, .12f, 0)),
                Panel(damageVignette, "BottomEdge", Bottom, 0, 28, 3200, 72, new Color(1, .16f, .12f, 0)),
                Panel(damageVignette, "LeftEdge", Left, 28, 0, 72, 1600, new Color(1, .16f, .12f, 0)),
                Panel(damageVignette, "RightEdge", new Vector2(1, .5f), -28, 0, 72, 1600, new Color(1, .16f, .12f, 0))
            };
            damageVignette.gameObject.SetActive(false);

            // Reticle, hitmarker and timer follow physical screen coordinates, even with an asymmetric notch.
            reticle = Rect(transform.parent, "Reticle", Middle, 0, 0, 40, 40);
            Panel(reticle, "Edge", Middle, 0, 0, 30, 30, new Color32(0, 0, 0, 115), 0, 4);
            reticleRing = Panel(reticle, "Ring", Middle, 0, 0, 28, 28, Color.white, 0, 1.5f);
            reticleDot = Panel(reticle, "Dot", Middle, 0, 0, 6, 6, new Color32(84, 255, 138, 255), 0, 4);

            hitmarker = Rect(transform.parent, "Hitmarker", Middle, 0, 0, 64, 64);
            hitTicks = new PanelShape[4];
            for (int i = 0; i < 4; i++)
            {
                float angle = 45f + i * 90f;
                var tick = Panel(hitmarker, "Tick", Middle, 0, 0, 4, 16, Cyan);
                tick.rectTransform.localRotation = Quaternion.Euler(0, 0, angle);
                tick.rectTransform.anchoredPosition = tick.rectTransform.localRotation * Vector3.up * 18f;
                hitTicks[i] = tick;
            }
            hitmarker.gameObject.SetActive(false);

            lifetime = Rect(transform.parent, "Drone lifespan", Middle, 0, 0, 1, 1);
            Panel(lifetime, "Edge", Middle, 0, 0, 88, 11, Plate, 4);
            remaining = Panel(lifetime, "Remaining", Middle, -40, 0, 80, 5, Cyan);
            remaining.rectTransform.pivot = Left;
            overlay = Fill(safe, "Controls");
            Dim(overlay);
            card = Panel(overlay, "Panel", Middle, 0, 0, 690, 478, Ink, 26).rectTransform;
            heading = ui.Label(card, "", Middle, 0, 166, 612, 85, 54, Color.white, true);
            message = ui.Label(card, "", Middle, 0, 66, 596, 110, 26, IceText);
            primary = ui.Button(card, "Primary", Middle, 0, -43, 436, 70, Cyan, Ink, null);
            secondary = ui.Button(card, "Secondary", Middle, 0, -127, 436, 65, Plate, IceText, null);
            quit = ui.Button(card, "Menu", Middle, 0, -197, 380, 54, Ink, IceText, game.ExitToMenu, 22);
            quit.GetComponentInChildren<Text>().text = "MAIN MENU";

            // Pause-only tactical tracking & grip tools (hidden on normal scan/results dialogs)
            pauseTools = Rect(card, "PauseTools", Middle, 0, -2, 616, 118);
            ui.Button(pauseTools, "RecenterGrip", Middle, -154, 28, 294, 48, Plate, Cyan, game.RecenterGrip, 18)
                .GetComponentInChildren<Text>().text = "RECENTER GRIP";
            ui.Button(pauseTools, "ResetTracking", Middle, 154, 28, 294, 48, Plate, Cyan, game.ResetTracking, 18)
                .GetComponentInChildren<Text>().text = "RESET TRACKING";
            flickLabel = ui.Button(pauseTools, "FlickReload", Middle, -154, -28, 294, 48, Plate, IceText, game.ToggleFlickReload, 17)
                .GetComponentInChildren<Text>();
            soundLabel = ui.Button(pauseTools, "SoundToggle", Middle, 154, -28, 294, 48, Plate, IceText, game.ToggleSoundInRound, 17)
                .GetComponentInChildren<Text>();
            pauseTools.gameObject.SetActive(false);

            SetActive(false);
        }

        public void SetActive(bool active)
        {
            hud.gameObject.SetActive(active);
            reticle.gameObject.SetActive(active);
            lifetime.gameObject.SetActive(false);
            if (!active) HideAllIndicators();
            overlay.gameObject.SetActive(!active);
            if (!active && hitmarker) hitmarker.gameObject.SetActive(false);
            if (!active && emptyCallout) emptyCallout.gameObject.SetActive(false);
        }

        public void UsePairingLabel() => recenter.GetComponentInChildren<Text>().text = "PAIR AGAIN";

        public void SetRecenterVisible(bool visible)
        {
            if (recenter) recenter.gameObject.SetActive(visible);
        }

        public void SetWave(int wave, bool show)
        {
            if (!waveBg) return;
            waveBg.gameObject.SetActive(show);
            if (show && waveLabel) waveLabel.text = "WAVE " + wave;
        }

        public void HideAllIndicators()
        {
            if (edgeArrows != null)
                for (int i = 0; i < edgeArrows.Length; i++)
                    if (edgeArrows[i]) edgeArrows[i].gameObject.SetActive(false);
            if (targetDiamonds != null)
                for (int i = 0; i < targetDiamonds.Length; i++)
                    if (targetDiamonds[i]) targetDiamonds[i].gameObject.SetActive(false);
        }

        // Places either an overhead red triangle (when visible on screen) or an edge-hugging red arrow pointing toward an off-screen drone/rival.
        public void ShowTargetIndicator(int slot, Vector3 screenPos, float pixelRadius, Rect viewport, bool showOverhead = true)
        {
            if (slot < 0 || slot >= MaxIndicators || indicatorLayer == null) return;
            var arr = edgeArrows[slot];
            var dia = targetDiamonds[slot];
            var bounds = indicatorLayer.rect;

            bool onScreen = screenPos.z > 0f && viewport.Contains(screenPos);
            if (onScreen)
            {
                if (arr) arr.gameObject.SetActive(false);
                if (dia)
                {
                    dia.gameObject.SetActive(showOverhead);
                    if (showOverhead)
                    {
                        float nx = (screenPos.x - viewport.x) / viewport.width - .5f;
                        float ny = (screenPos.y - viewport.y + pixelRadius * 1.18f) / viewport.height - .5f;
                        dia.anchoredPosition = new Vector2(nx * bounds.width, Mathf.Clamp(ny * bounds.height, -bounds.height * .46f, bounds.height * .46f));
                    }
                }
                return;
            }

            if (dia) dia.gameObject.SetActive(false);
            if (!arr) return;
            arr.gameObject.SetActive(true);

            Vector2 center = viewport.center;
            Vector2 dir = new Vector2(screenPos.x - center.x, screenPos.y - center.y);
            if (screenPos.z <= 0f) dir = -dir;
            if (dir.sqrMagnitude < .001f) dir = Vector2.right;
            dir.Normalize();

            float marginX = bounds.width * .42f;
            float marginY = bounds.height * .36f;
            float tx = Mathf.Abs(dir.x) > .001f ? marginX / Mathf.Abs(dir.x) : float.MaxValue;
            float ty = Mathf.Abs(dir.y) > .001f ? marginY / Mathf.Abs(dir.y) : float.MaxValue;
            float scale = Mathf.Min(tx, ty);
            arr.anchoredPosition = dir * scale;
            float angleDeg = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f;
            arr.localRotation = Quaternion.Euler(0f, 0f, angleDeg);
        }

        public void SetTorchState(bool on)
        {
            if (torchRing) torchRing.color = on ? Orange : IceText;
            if (torchLabel) torchLabel.color = on ? Orange : IceText;
        }

        public void SetAimState(bool aiming, float spread, bool lockedTarget)
        {
            if (aimRing) aimRing.color = aiming ? Cyan : IceText;
            if (aimCore) aimCore.color = aiming ? new Color32(28, 128, 128, 120) : Color.clear;
            if (aimLabel) aimLabel.color = aiming ? Cyan : IceText;
            if (reticle)
            {
                float scale = Mathf.Lerp(1f + spread * .65f, .62f, aiming ? .85f : 0f);
                reticle.localScale = Vector3.one * scale;
            }
            if (reticleRing)
            {
                var baseColor = lockedTarget ? Cyan : Color.white;
                baseColor.a = aiming ? .22f : .92f;
                reticleRing.color = baseColor;
            }
            if (reticleDot)
            {
                Color dotColor = lockedTarget ? Orange : new Color(.33f, 1f, .54f, 1f);
                dotColor.a = aiming ? .24f : 1f;
                reticleDot.color = dotColor;
            }
        }

        public void FlashHit(bool elimination = false)
        {
            hitUntil = Time.unscaledTime + (elimination ? .28f : .17f);
            if (!hitmarker) return;
            hitmarker.gameObject.SetActive(true);
            hitmarker.localScale = Vector3.one * (elimination ? 1.32f : 1.05f);
            var col = elimination ? Orange : Cyan;
            foreach (var t in hitTicks) t.color = col;
        }

        public void FlashDamage()
        {
            damageUntil = Time.unscaledTime + .42f;
            if (damageVignette) damageVignette.gameObject.SetActive(true);
        }

        public void Dialog(string title, string description, string ok, UnityAction accept,
            string other = null, UnityAction alternate = null, bool scan = false)
        {
            SetActive(false);
            if (pauseTools) pauseTools.gameObject.SetActive(false);
            heading.text = title;
            message.text = description;
            card.anchoredPosition = scan ? new Vector2(0, -215) : Vector2.zero;
            card.sizeDelta = new Vector2(690, scan ? 250 : 478);
            overlay.GetChild(0).gameObject.SetActive(!scan);
            reticle.gameObject.SetActive(scan);
            heading.rectTransform.anchoredPosition = new Vector2(0, scan ? 82 : 166);
            heading.fontSize = heading.resizeTextMaxSize = scan ? 30 : 54;
            message.rectTransform.anchoredPosition = new Vector2(0, scan ? 30 : 66);
            message.rectTransform.sizeDelta = new Vector2(596, scan ? 56 : 110);
            ActionButton(primary, ok, accept, scan ? -154 : 0, scan ? -33 : -43, scan ? 288 : 436);
            ActionButton(secondary, other, alternate, scan ? 154 : 0, scan ? -33 : -127, scan ? 288 : 436);
            ((RectTransform)quit.transform).anchoredPosition = new Vector2(0, scan ? -95 : -197);
        }

        public void PauseDialog(string title, string description, string ok, UnityAction accept,
            string other, UnityAction alternate, bool flickOn, bool soundOn)
        {
            SetActive(false);
            heading.text = title;
            message.text = description;
            card.anchoredPosition = Vector2.zero;
            card.sizeDelta = new Vector2(704, 548);
            overlay.GetChild(0).gameObject.SetActive(true);
            reticle.gameObject.SetActive(false);
            heading.rectTransform.anchoredPosition = new Vector2(0, 204);
            heading.fontSize = heading.resizeTextMaxSize = 48;
            message.rectTransform.anchoredPosition = new Vector2(0, 134);
            message.rectTransform.sizeDelta = new Vector2(612, 64);
            if (pauseTools)
            {
                pauseTools.gameObject.SetActive(true);
                pauseTools.anchoredPosition = new Vector2(0, 42);
                UpdatePauseToggles(flickOn, soundOn);
            }
            ActionButton(primary, ok, accept, 0, -64, 436);
            ActionButton(secondary, other, alternate, 0, -142, 436);
            ((RectTransform)quit.transform).anchoredPosition = new Vector2(0, -216);
        }

        public void UpdatePauseToggles(bool flickOn, bool soundOn)
        {
            if (flickLabel) flickLabel.text = "FLICK RELOAD: " + (flickOn ? "ON" : "OFF");
            if (soundLabel) soundLabel.text = "SOUND: " + (soundOn ? "ON" : "OFF");
        }

        static void ActionButton(Button button, string label, UnityAction action, int x, int y, int width)
        {
            button.gameObject.SetActive(label != null);
            var rect = (RectTransform)button.transform;
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(width, rect.sizeDelta.y);
            var text = button.GetComponentInChildren<Text>(true);
            text.rectTransform.sizeDelta = new Vector2(width - 24, 55);
            text.text = label ?? "";
            button.onClick.RemoveAllListeners();
            if (action != null) button.onClick.AddListener(action);
            button.interactable = action != null;
        }

        public void Hint(string text, Color color, float seconds = 1.4f)
        {
            prompt.color = color;
            prompt.text = text;
            promptUntil = Time.unscaledTime + seconds;
            promptBg.gameObject.SetActive(true);
        }

        public void HideLifespan() => lifetime.gameObject.SetActive(false);

        public void ShowTarget(Vector3 screen, float radius, float fraction, Rect viewport)
        {
            bool visible = screen.z > 0 && viewport.Contains(screen);
            lifetime.gameObject.SetActive(visible && fraction > 0);
            if (!visible || fraction <= 0) return;
            var bounds = ((RectTransform)lifetime.parent).rect;
            lifetime.anchoredPosition = new Vector2(
                ((screen.x - viewport.x) / viewport.width - .5f) * bounds.width,
                ((screen.y - viewport.y - radius) / viewport.height - .525f) * bounds.height);
            remaining.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 80 * fraction);
            remaining.color = fraction < .3f ? Red : Cyan;
        }

        public void Render(TrainingRound round, TrainingRules rules, string modeName)
        {
            RenderValues(round.Health, round.Score, round.Ammo, round.Reserve, round.SecondsLeft,
                round.Reloading, round.ReloadRemaining, rules, modeName);
        }

        public void RenderValues(int currentHealth, int currentScore, int currentAmmo, int currentReserve,
            float currentSecondsLeft, bool currentReloading, float currentReloadRemaining, TrainingRules rules, string modeName)
        {
            mode.text = modeName;
            if (lastHealth != currentHealth)
            {
                if (lastHealth > currentHealth) FlashDamage();
                lastHealth = currentHealth;
                health.text = lastHealth.ToString();
                healthFill.rectTransform.sizeDelta = new Vector2(188f * lastHealth / rules.MaxHealth, 4);
                healthFill.color = lastHealth <= rules.MaxHealth * .3f ? Red : Cyan;
            }
            if (lastScore != currentScore)
            {
                lastScore = currentScore;
                points.text = lastScore.ToString();
            }
            int time = Mathf.CeilToInt(currentSecondsLeft);
            if (lastTime != time)
            {
                lastTime = time;
                clock.text = $"{time / 60:00}:{time % 60:00}";
                clock.color = time <= 10 ? Red : Color.white;
            }
            if (lastAmmo != currentAmmo || lastReserve != currentReserve)
            {
                lastAmmo = currentAmmo;
                lastReserve = currentReserve;
                energy.text = $"{lastAmmo}  /  {lastReserve}";
                energy.color = currentAmmo == 0 ? Red : Color.white;
            }
            if (emptyCallout)
            {
                bool showEmpty = currentAmmo == 0 && !currentReloading && currentReserve > 0 && hud.gameObject.activeSelf;
                emptyCallout.gameObject.SetActive(showEmpty);
                if (showEmpty)
                {
                    var c = Red;
                    c.a = .55f + .45f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 6f));
                    emptyCallout.color = c;
                }
            }
            reloadText.text = currentReloading ? "RELOADING" : currentReserve == 0 ? "NO RESERVE" : "RELOAD";
            reloadText.color = currentAmmo == 0 && !currentReloading ? Orange : Cyan;
            float value = currentReloading ? 1 - currentReloadRemaining / rules.ReloadSeconds :
                (float)currentAmmo / rules.MagazineSize;
            reloadFill.rectTransform.sizeDelta = new Vector2(188 * value, 5);
            reloadFill.gameObject.SetActive(currentReloading);
            if (ammoSegments != null)
            {
                int lit = Mathf.RoundToInt((float)currentAmmo / Mathf.Max(1, rules.MagazineSize) * ammoSegments.Length);
                for (int i = 0; i < ammoSegments.Length; i++)
                {
                    ammoSegments[i].gameObject.SetActive(!currentReloading);
                    if (!currentReloading)
                    {
                        ammoSegments[i].color = i < lit
                            ? (currentAmmo <= 6 ? Orange : Color.white)
                            : new Color32(48, 66, 82, 160);
                    }
                }
            }
            if (promptBg.gameObject.activeSelf && Time.unscaledTime > promptUntil)
                promptBg.gameObject.SetActive(false);

            float now = Time.unscaledTime;
            if (hitmarker && hitmarker.gameObject.activeSelf)
            {
                if (now > hitUntil) hitmarker.gameObject.SetActive(false);
                else
                {
                    float k = (hitUntil - now) / .18f;
                    hitmarker.localScale = Vector3.one * Mathf.Lerp(.85f, 1.25f, k);
                }
            }
            if (damageVignette && damageVignette.gameObject.activeSelf)
            {
                if (now > damageUntil) damageVignette.gameObject.SetActive(false);
                else
                {
                    float alpha = Mathf.Clamp01((damageUntil - now) / .42f) * .60f;
                    var col = new Color(.95f, .14f, .12f, alpha);
                    foreach (var edge in damageEdges) edge.color = col;
                }
            }
        }
    }
}
