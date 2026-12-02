using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace DoctorHelp
{
    // "Later that night..." card shared by Endday_Cutscene and the DiningRoom entrance: on black, the line fades in
    // over `fade` seconds, holds `narration` seconds and fades out over `fade` seconds.
    public static class NightNarration
    {
        public static float Total(float fade, float narration) => narration + 2f * fade;

        public static float Alpha(float elapsed, float fade, float narration)
        {
            float total = Total(fade, narration);
            return fade > 0f ? Mathf.Clamp01(Mathf.Min(elapsed, total - elapsed) / fade) : 1f;
        }

        public static async Task PlayAsync(CanvasGroup text, float fade, float narration, CancellationToken token)
        {
            if (text == null) return;
            text.alpha = 0f;
            text.gameObject.SetActive(true);
            try
            {
                float total = Total(fade, narration);
                for (float elapsed = 0f; elapsed < total; elapsed += Time.deltaTime)
                {
                    text.alpha = Alpha(elapsed, fade, narration);
                    await Awaitable.NextFrameAsync(token);
                }
            }
            finally
            {
                if (text != null) { text.alpha = 0f; text.gameObject.SetActive(false); }
            }
        }
    }
}
