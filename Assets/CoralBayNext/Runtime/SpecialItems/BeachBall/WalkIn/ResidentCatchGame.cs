using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace CoralBayNext.Presentation
{
    [DefaultExecutionOrder(150)]
    internal sealed class ResidentCatchGame : MonoBehaviour
    {
        internal const int Reward = 150;
        IslandResidents island;
        GlobalEconomyManager wallet;
        Font font;
        WalkBackpack bag;
        IslandResident active;
        int rounds;
        string instruction;
        readonly Dictionary<IslandResident, Marker> markers = new();
        readonly List<IslandResident> choices = new();
        readonly List<Rect> actionRects = new();
        readonly Vector3[] corners = new Vector3[4];
        static readonly Key[] shortcuts = { Key.F, Key.G, Key.H, Key.J, Key.K, Key.L };
        RectTransform overlay;
        Sprite bubble;
        Texture2D bubbleTexture;

        sealed class Marker
        {
            internal RectTransform root;
            internal Image icon;
            internal RectTransform panel;
            internal WalkPromptLayout layout;
            internal Key displayedKey;
        }

        internal static ResidentCatchGame For(IslandResidents owner)
        {
            if (!owner.player) return null;
            if (owner.TryGetComponent<ResidentCatchGame>(out var existing)) return existing;
            var game = owner.gameObject.AddComponent<ResidentCatchGame>();
            game.island = owner;
            game.font = IslandUIFont.Display;
            game.wallet = FindAnyObjectByType<GlobalEconomyManager>();
            return game;
        }

        internal bool IsActive(IslandResident actor) => active == actor;
        internal void Prompt(string message) => instruction = message;

        internal bool Score(IslandResident actor)
        {
            if (actor != active || ++rounds < 3) return false;
            wallet.Economy.AddMoney(Reward, DateTime.UtcNow);
            End(actor, GameText.Format("ResidentCatchGame.Score", Reward));
            return true;
        }

        internal void End(IslandResident actor, string farewell = null)
        {
            if (ReferenceEquals(active, null) || !ReferenceEquals(active, actor)) return;
            active = null;
            if (bag) bag.SetActivityAim(false);
            CatchFarewell.Show(actor, island ? island.player : null, font, farewell ?? GameText.Get("ResidentCatchGame.End"));
        }

        void OnDisable() => End(active);

        // A rounded shell-coloured speech balloon, with three ink dots and a small tapered tail.
        Sprite MakeBubble()
        {
            const int w = 96, h = 72;
            bubbleTexture = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[w * h];
            var paper = new Color32(255, 239, 205, 255);
            var ink = new Color32(30, 70, 70, 255);
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                var corner = new Vector2(Mathf.Max(Mathf.Abs(x - 48) - 22, 0), Mathf.Max(Mathf.Abs(y - 42) - 5, 0));
                float edge = 23 - corner.magnitude;
                if (y < 24) edge = Mathf.Max(edge, Mathf.Min(x - (26 - y * .12f), 25 + y * .95f - x));
                var color = Color.Lerp(ink, paper, Mathf.Clamp01(edge - 2));
                if (y > 33 && y < 51 && x >= 24 && x < 72)
                {
                    float dot = Vector2.Distance(new Vector2((x - 24) % 16, y - 42), new Vector2(8, 0));
                    color = Color.Lerp(ink, color, Mathf.Clamp01(dot - 4));
                }
                color.a = Mathf.Clamp01(edge);
                pixels[y * w + x] = color;
            }
            bubbleTexture.SetPixels32(pixels);
            bubbleTexture.Apply(false, true);
            return Sprite.Create(bubbleTexture, new Rect(0, 0, w, h), new Vector2(.5f, .5f));
        }

        Marker MakeMarker(IslandResident actor)
        {
            if (!overlay)
            {
                var canvas = new GameObject("Resident invitations", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
                canvas.transform.SetParent(transform, false);
                canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
                var scaler = canvas.GetComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1280, 720);
                overlay = (RectTransform)canvas.transform;
                bubble = MakeBubble();
            }
            var root = new GameObject("Resident speech", typeof(RectTransform)).GetComponent<RectTransform>();
            root.SetParent(overlay, false);
            var icon = new GameObject("Speech bubble", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            icon.rectTransform.SetParent(root, false);
            icon.rectTransform.sizeDelta = new Vector2(38, 29);
            icon.sprite = bubble;
            icon.raycastTarget = false;
            var panel = new GameObject("Reply", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            panel.rectTransform.SetParent(root, false);
            panel.rectTransform.pivot = new Vector2(0, .5f);
            panel.rectTransform.anchoredPosition = new Vector2(22, -10);
            panel.color = new Color32(25, 59, 60, 242);
            panel.raycastTarget = false;
            var label = new GameObject("Caption", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            label.rectTransform.SetParent(panel.transform, false);
            label.font = font;
            label.fontSize = 16;
            label.color = new Color32(255, 239, 206, 255);
            label.alignment = TextAnchor.MiddleCenter;
            label.raycastTarget = false;
            var marker = new Marker { root = root, icon = icon, panel = panel.rectTransform, layout = new WalkPromptLayout(label) };
            markers.Add(actor, marker);
            return marker;
        }

        static bool OffersCatch(IslandResident guest) =>
            guest.Item is WalkBeachBall ball && ball && ball.Play != null && ball.Play.Offering;

        void LateUpdate()
        {
            if (!island || !island.player)
            {
                if (overlay) overlay.gameObject.SetActive(false);
                return;
            }
            var player = island.player;
            if (!bag) bag = player.GetComponentInChildren<WalkBackpack>(true);
            var camera = player.ViewCamera;
            bool visible = camera && !player.Paused && !player.MenuOpen;
            if (overlay) overlay.gameObject.SetActive(visible);
            choices.Clear();
            bool invites = visible && !active && player.CanSpeak && wallet && wallet.Economy != null;
            // Keep the order stable while residents move past each other.
            foreach (var guest in island.guests)
            {
                if (!invites || !guest || !OffersCatch(guest)) continue;
                var offset = guest.MarkerPosition - player.cameraAnchor.position;
                if (offset.sqrMagnitude < 36 && Vector3.Dot(camera.transform.forward, offset.normalized) >= .55f &&
                    !Physics.Linecast(player.cameraAnchor.position, guest.MarkerPosition,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) choices.Add(guest);
            }
            int first = player.HasFacilityAction ? 1 : 0;
            var area = WalkPromptLayout.VisibleArea(camera);
            actionRects.Clear();
            if (player.VisibleFacilityPrompt is RectTransform facility)
            {
                facility.GetWorldCorners(corners);
                actionRects.Add(Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y));
            }
            foreach (var guest in island.guests)
            {
                if (!guest) continue;
                bool offer = invites && OffersCatch(guest);
                bool status = guest == active;
                var anchor = guest.MarkerPosition;
                var screen = visible ? camera.WorldToScreenPoint(anchor) : Vector3.zero;
                bool show = visible && (offer || status) && screen.z > 0 && camera.pixelRect.Contains(screen) &&
                    (status || (anchor - player.transform.position).sqrMagnitude <= 24 * 24);
                if (!markers.TryGetValue(guest, out var marker))
                {
                    if (!show) continue;
                    marker = MakeMarker(guest);
                }
                marker.root.gameObject.SetActive(show);
                if (!show) { marker.displayedKey = Key.None; continue; }
                var halfIcon = marker.icon.rectTransform.rect.size * (.5f * overlay.lossyScale.x);
                screen.x = Mathf.Clamp(screen.x, area.xMin + halfIcon.x, area.xMax - halfIcon.x);
                screen.y = Mathf.Clamp(screen.y, area.yMin + halfIcon.y, area.yMax - halfIcon.y);
                RectTransformUtility.ScreenPointToWorldPointInRectangle(overlay, screen, null, out var position);
                marker.root.position = position;
                int index = choices.IndexOf(guest);
                var key = index >= 0 && first + index < shortcuts.Length && bag && bag.CanClearQuickSlot(0) && !active
                    ? shortcuts[first + index] : Key.None;
                if (key != Key.None && marker.displayedKey == key && Keyboard.current?[key].wasPressedThisFrame == true &&
                    guest.Item is WalkBeachBall ball && ball.Play.Offering)
                {
                    if (!bag.TryClearQuickSlot(0))
                    {
                        CatchFarewell.Show(guest, player, font, GameText.Get("ResidentCatchGame.LateUpdate"));
                        continue;
                    }
                    if (!ball.Play.Join()) continue;
                    if (bag.HandUses(WalkBackpack.Hand.Left, HandAction.Primary)) bag.UnequipHand(WalkBackpack.Hand.Left);
                    bag.TrySelectQuickSlot(0, WalkBackpack.Hand.Right);
                    bag.SetActivityAim(true);
                    active = guest;
                    rounds = 0;
                    instruction = GameText.Get("ResidentCatchGame.LateUpdate.2");
                    key = Key.None;
                }
                marker.displayedKey = key;
                marker.icon.gameObject.SetActive(guest != active && !status);
                string caption = guest == active ? GameText.Format("ResidentCatchGame.LateUpdate.3", rounds, instruction) :
                    key != Key.None ? GameText.Format("ResidentCatchGame.LateUpdate.4", key) : null;
                marker.panel.gameObject.SetActive(caption != null);
                if (caption == null) continue;
                marker.layout.Fit(caption, area, 280);
                actionRects.Add(marker.layout.Place(screen, new Vector2(22, -10), area, actionRects));
            }
        }

        void OnDestroy()
        {
            if (bubble) Destroy(bubble);
            if (bubbleTexture) Destroy(bubbleTexture);
        }
    }
}
