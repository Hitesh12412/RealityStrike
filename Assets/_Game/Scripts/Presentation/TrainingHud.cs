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

        RectTransform hud, overlay, card, reticle, lifetime, hitmarker, damageVignette;
        Text health, points, clock, energy, reloadText, prompt, mode, heading, message, model, aimLabel;
        public void Model(string title) => model.text = title + "    >";
        Button primary, secondary, quit, recenter, torch;
        PanelShape healthFill, reloadFill, remaining, promptBg, aimRing, aimCore, reticleRing, reticleDot, torchRing;
        Text torchLabel;
        PanelShape[] ammoSegments;
        PanelShape[] damageEdges;
        PanelShape[] hitTicks;
        int lastHealth = -1, lastAmmo = -1, lastReserve = -1, lastScore = -1, lastTime = -1;
        float promptUntil, hitUntil, damageUntil;

        public void Build(RectTransform safe, Font body, Font title, TrainingController game)
        {
            var ui = new ScreenUI(body, title);
            shot = game.Fire;
            hud = Fill(safe, "Round");
            var hp = Panel(hud, "Health", TL, 155, -64, 246, 78, Plate, 13).transform;
            Panel(hp, "Cross", Left, 32, 7, 22, 8, Cyan);
            Panel(hp, "Cross", Left, 32, 7, 8, 22, Cyan);
            health = ui.Label(hp, "100", Left, 96, 8, 84, 50, 32, Color.white, true);
            mode = ui.Label(hp, "CAMERA", Left, 188, 8, 99, 42, 18, IceText);
            Panel(hp, "Track", Left, 123, -21, 202, 7, new Color32(54, 75, 90, 255));
            healthFill = Panel(hp, "Health bar", Left, 22, -21, 202, 7, Cyan);
            healthFill.rectTransform.pivot = Left;

            clock = ui.Label(Panel(hud, "Timer", Top, 0, -59, 178, 69, Plate, 12).transform,
                "03:00", Middle, 0, 0, 152, 62, 38, Color.white, true);
            var score = Panel(hud, "Score", TR, -232, -59, 192, 68, Plate, 12).transform;
            ui.Label(score, "PTS", Left, 38, 0, 54, 46, 20, Cyan);
            points = ui.Label(score, "0", Left, 122, 0, 103, 60, 35, Color.white, true);
            var pause = Panel(hud, "Pause", TR, -73, -60, 79, 71, Plate, 12);
            Clickable(pause, game.Pause);
            Panel(pause.transform, "Bar", Middle, -9, 0, 9, 28, Color.white);
            Panel(pause.transform, "Bar", Middle, 9, 0, 9, 28, Color.white);

            model = ui.Button(hud, "Swap", BL, 151, 210, 231, 65, Plate, Cyan, game.Swap, 23)
                .GetComponentInChildren<Text>();
            var reload = Panel(hud, "Reload", BL, 151, 107, 231, 126, Plate, 16);
            Clickable(reload, game.Reload);
            energy = ui.Label(reload.transform, "30  /  90", Middle, 0, 27, 210, 54, 36, Color.white, true);
            reloadText = ui.Label(reload.transform, "RELOAD", Middle, 0, -14, 209, 34, 21, Cyan);
            ammoSegments = new PanelShape[30];
            for (int i = 0; i < 30; i++)
                ammoSegments[i] = Panel(reload.transform, "Seg", Left, 14f + i * 6.95f, -43, 4.4f, 12, Color.white);
            reloadFill = Panel(reload.transform, "Charge", Left, 13, -49, 204, 5, Cyan);
            reloadFill.rectTransform.pivot = Left;

            // Circular AIM button on bottom-left above Swap/Reload area (matches reference video)
            var aim = Panel(hud, "Aim", BL, 118, 330, 128, 128, Plate, 0, 64);
            Clickable(aim, game.ToggleAim);
            aimRing = Panel(aim.transform, "Edge", Middle, 0, 0, 118, 118, IceText, 0, 5);
            aimCore = Panel(aim.transform, "Inner", Middle, 0, 0, 102, 102, new Color32(14, 38, 56, 200), 0, 52);
            aimLabel = ui.Label(aim.transform, "AIM", Middle, 0, 0, 88, 48, 26, IceText, true);

            var fire = Panel(hud, "Fire", BR, -134, 126, 155, 155, Plate, 0, 80);
            var holdFire = fire.gameObject.AddComponent<HoldFire>();
            holdFire.Controller = game;
            Clickable(fire, () => { if (!holdFire.ConsumedDownRecently) game.FireCenter(); });
            Panel(fire.transform, "Edge", Middle, 0, 0, 145, 145, Orange, 0, 5);
            Panel(fire.transform, "Inner", Middle, 0, 0, 130, 130, Orange, 0, 66);
            ui.Label(fire.transform, "FIRE", Middle, 0, 0, 106, 60, 31, Ink, true);
            recenter = ui.Button(hud, "RE-CENTER", TR, -138, -130, 188, 50, Plate, Cyan, game.RecenterDuelShields, 19);
            recenter.gameObject.SetActive(false);
            var torchBg = Panel(hud, "Torch", BR, -278, 72, 74, 74, Plate, 0, 38);
            torchRing = Panel(torchBg.transform, "Edge", Middle, 0, 0, 68, 68, IceText, 0, 3);
            torchLabel = ui.Label(torchBg.transform, "LIGHT", Middle, 0, 0, 58, 30, 14, IceText, true);
            torch = Clickable(torchBg, game.ToggleTorch);
            promptBg = Panel(hud, "Message", Bottom, 0, 67, 530, 56, Plate, 11);
            prompt = ui.Label(promptBg.transform, "", Middle, 0, 0, 494, 46, 24, IceText);
            promptBg.gameObject.SetActive(false);

            // Screen-edge damage vignette (non-raycast)
            damageVignette = Fill(transform.parent, "Damage vignette");
            damageVignette.SetAsFirstSibling();
            damageEdges = new[]
            {
                Panel(damageVignette, "TopEdge", Top, 0, -28, 3200, 64, new Color(1, .16f, .12f, 0)),
                Panel(damageVignette, "BottomEdge", Bottom, 0, 28, 3200, 64, new Color(1, .16f, .12f, 0)),
                Panel(damageVignette, "LeftEdge", Left, 28, 0, 64, 1600, new Color(1, .16f, .12f, 0)),
                Panel(damageVignette, "RightEdge", new Vector2(1, .5f), -28, 0, 64, 1600, new Color(1, .16f, .12f, 0))
            };
            damageVignette.gameObject.SetActive(false);

            // Reticle, hitmarker and timer follow physical screen coordinates, even with an asymmetric notch.
            reticle = Rect(transform.parent, "Reticle", Middle, 0, 0, 40, 40);
            Panel(reticle, "Edge", Middle, 0, 0, 39, 39, Ink, 0, 5);
            reticleRing = Panel(reticle, "Ring", Middle, 0, 0, 36, 36, Color.white, 0, 2);
            reticleDot = Panel(reticle, "Dot", Middle, 0, 0, 6, 6, Cyan, 0, 4);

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
            SetActive(false);
        }

        public void SetActive(bool active)
        {
            hud.gameObject.SetActive(active);
            reticle.gameObject.SetActive(active);
            lifetime.gameObject.SetActive(false);
            overlay.gameObject.SetActive(!active);
            if (!active && hitmarker) hitmarker.gameObject.SetActive(false);
        }

        public void SetRecenterVisible(bool visible)
        {
            if (recenter) recenter.gameObject.SetActive(visible);
        }

        public void SetTorchState(bool on)
        {
            if (torchRing) torchRing.color = on ? Orange : IceText;
            if (torchLabel) torchLabel.color = on ? Orange : IceText;
        }

        public void SetAimState(bool aiming, float spread, bool lockedTarget)
        {
            if (aimRing) aimRing.color = aiming ? Cyan : IceText;
            if (aimCore) aimCore.color = aiming ? new Color32(28, 128, 128, 220) : new Color32(14, 38, 56, 200);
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
                var dotColor = lockedTarget ? Orange : Cyan;
                dotColor.a = aiming ? .2f : 1f;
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
            damageUntil = Time.unscaledTime + .38f;
            if (damageVignette) damageVignette.gameObject.SetActive(true);
        }

        public void Dialog(string title, string description, string ok, UnityAction accept,
            string other = null, UnityAction alternate = null, bool scan = false)
        {
            SetActive(false);
            heading.text = title;
            message.text = description;
            // While scanning keep the center and the floor visible above the controls.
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
                healthFill.rectTransform.sizeDelta = new Vector2(202f * lastHealth / rules.MaxHealth, 7);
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
            reloadText.text = currentReloading ? "RELOADING" : currentReserve == 0 ? "NO RESERVE" : "RELOAD";
            reloadText.color = currentAmmo == 0 && !currentReloading ? Orange : Cyan;
            float value = currentReloading ? 1 - currentReloadRemaining / rules.ReloadSeconds :
                (float)currentAmmo / rules.MagazineSize;
            reloadFill.rectTransform.sizeDelta = new Vector2(204 * value, 5);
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
                    float alpha = Mathf.Clamp01((damageUntil - now) / .38f) * .55f;
                    var col = new Color(.95f, .14f, .12f, alpha);
                    foreach (var edge in damageEdges) edge.color = col;
                }
            }
        }
    }
}
