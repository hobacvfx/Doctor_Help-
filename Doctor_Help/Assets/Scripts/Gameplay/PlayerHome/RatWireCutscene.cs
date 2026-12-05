using System;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace DoctorHelp
{
    // Shared pieces of the basement rat cutscenes (PowerOutageIntro on day 2, RatDefenseIntro on day 5).
    //  - PlayRatAsync: from black, one ordinary rat already partway along the water pipe runs the rest of it under the
    //    normal basement rules, the camera following it to the generator, bites the wire, and the scene fades out
    //    afterBreakSeconds after the wire snaps. The generator runs until then.
    //  - Screen-rect and timing helpers used by both tutorials.
    internal static class RatWireCutscene
    {
        internal static async Task PlayRatAsync(SceneTransitionFade fade, PlayerHomeCameraFollow cameraFollow,
            float startFraction, float afterBreakSeconds, float timeoutSeconds, CancellationToken token)
        {
            var service = BasementDefenseService.Instance;
            if (service == null || !service.IsRunning)
            {
                Debug.LogWarning("Rat cutscene: the basement simulation is not running; the rat scene is skipped.");
                return;
            }
            int ratId = service.BeginScriptedRat(startFraction);
            Vector2 focus = service.TryGetRatPosition(ratId, out var start) ? start : (Vector2)cameraFollow.transform.position;
            cameraFollow.BeginTutorialFocus(focus, .01f);
            await Awaitable.NextFrameAsync(token); // The camera settles in LateUpdate before the reveal.
            var reveal = fade.RevealAsync(token);

            // Follow the rat; once it reaches the generator it becomes the wiring rat (BreakWire), which stays there.
            float until = Time.unscaledTime + timeoutSeconds;
            var simulation = service.Simulation;
            while (!simulation.GeneratorBroken && Time.unscaledTime < until)
            {
                if (service.TryGetRatPosition(ratId, out var at)) focus = at;
                else if (!service.WireUnderAttack) break; // Gone without reaching the wire (eaten or shot).
                cameraFollow.BeginTutorialFocus(focus, .01f);
                await Awaitable.NextFrameAsync(token);
            }
            await reveal;
            if (!simulation.GeneratorBroken)
                Debug.LogWarning("Rat cutscene: the rat did not break the wire (caught by a plant or timed out).");
            await WaitAsync(afterBreakSeconds, token);
            await fade.CoverAsync(token);
        }

        internal static async Task WaitAsync(float seconds, CancellationToken token)
        {
            float until = Time.unscaledTime + seconds;
            while (Time.unscaledTime < until) await Awaitable.NextFrameAsync(token);
        }

        internal static string[] Lines(string text) => string.IsNullOrWhiteSpace(text)
            ? Array.Empty<string>()
            : text.Replace("\r\n", "\n").Replace('\r', '\n').Trim('\n').Split('\n');

        internal static bool TryScreenRect(Bounds bounds, Camera camera, out Rect rect)
        {
            rect = default;
            if (camera == null) return false;
            Vector2 min = camera.WorldToScreenPoint(bounds.min);
            Vector2 max = camera.WorldToScreenPoint(bounds.max);
            rect = Rect.MinMaxRect(Mathf.Min(min.x, max.x), Mathf.Min(min.y, max.y), Mathf.Max(min.x, max.x), Mathf.Max(min.y, max.y));
            return rect.width > 0 && rect.height > 0;
        }

        // Screen rect of a Screen Space Overlay UI element.
        internal static Rect ScreenRect(RectTransform rect)
        {
            Vector2 min = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.min));
            Vector2 max = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.max));
            return Rect.MinMaxRect(Mathf.Min(min.x, max.x), Mathf.Min(min.y, max.y), Mathf.Max(min.x, max.x), Mathf.Max(min.y, max.y));
        }

        // A world button the tutorial points at, when it is on screen and usable.
        internal static bool TryButtonRect(DeskActionButton button, out Rect rect)
        {
            rect = default;
            return button != null && button.isActiveAndEnabled && button.HitArea != null &&
                TryScreenRect(button.HitArea.bounds, button.TargetCamera, out rect);
        }

        // Camera point centred on the generator (its Repair button sits right above it).
        internal static Vector2 GeneratorFocus(BasementDefenseView defense, Vector3 fallback)
        {
            var upgrades = defense != null ? defense.GeneratorUpgrades : null;
            return upgrades != null && upgrades.TryGetGeneratorBounds(out var bounds) ? (Vector2)bounds.center : (Vector2)fallback;
        }

        // From black: frames the generator, places the player just past the right edge of that frame and walks him in
        // to stand beside the generator, inside the frame. The generator and the basement stand are too far apart to
        // share one portrait frame, so the stand is only the fallback when the generator cannot be measured.
        internal static async Task WalkInToGeneratorAsync(SceneTransitionFade fade, PlayerHomeCameraFollow cameraFollow,
            PlayerHomeMovement player, BasementDefenseView defense, Transform entry, Transform fallbackStand,
            float timeout, CancellationToken token)
        {
            cameraFollow.BeginTutorialFocus(GeneratorFocus(defense, fallbackStand.position), .01f);
            // The camera moves in LateUpdate, after this continuation resumes: wait until it is really there
            // before measuring the frame (measuring earlier used the reception frame and dropped the player
            // off the basement floor).
            float settleUntil = Time.unscaledTime + 1f;
            while (!cameraFollow.TutorialFocusComplete && Time.unscaledTime < settleUntil)
                await Awaitable.NextFrameAsync(token);

            float start = entry.position.x, target = fallbackStand.position.x;
            var camera = cameraFollow.GetComponent<Camera>();
            if (camera == null) camera = Camera.main;
            var upgrades = defense != null ? defense.GeneratorUpgrades : null;
            if (camera != null && upgrades != null && upgrades.TryGetGeneratorBounds(out var generator))
            {
                float depth = Mathf.Abs(entry.position.z - camera.transform.position.z);
                float left = camera.ViewportToWorldPoint(new Vector3(0f, .5f, depth)).x;
                float right = camera.ViewportToWorldPoint(new Vector3(1f, .5f, depth)).x;
                float width = right - left;
                target = Mathf.Clamp(generator.max.x + width * .08f, generator.center.x, right - width * .18f);
                // The art is wider than the body: start fully out of frame, but never past the basement entry
                // (beyond it there is no basement floor).
                start = Mathf.Min(right + width * .3f, entry.position.x);
            }
            player.PlaceAtEntrance(new Vector3(start, entry.position.y, entry.position.z));
            await Awaitable.NextFrameAsync(token);
            await fade.RevealAsync(token);

            player.SetAutomaticDestination(target);
            float until = Time.unscaledTime + timeout;
            while (Mathf.Abs(player.Position.x - target) > .05f && Time.unscaledTime < until)
                await Awaitable.NextFrameAsync(token);
            player.SetAutomaticDestination(null);
        }
    }
}
