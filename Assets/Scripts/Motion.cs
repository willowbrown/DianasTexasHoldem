using UnityEngine;

namespace HoldEm
{
    /// <summary>Slides a card from the deck to where it belongs, spinning as it goes.</summary>
    public sealed class FlyingCard : MonoBehaviour
    {
        private const float Seconds = 0.35f;

        private Vector3 from, to, size;
        private Quaternion rotation;
        private float time;
        private Sounds sounds;

        public void Begin(Vector3 start, float delay, Sounds player)
        {
            sounds = player;
            from = start;
            to = transform.localPosition;
            size = transform.localScale;
            rotation = transform.localRotation;
            time = -delay;

            // Hidden until its turn to be dealt.
            transform.localScale = Vector3.zero;
            transform.localPosition = from;
        }

        private void Update()
        {
            time += Time.deltaTime;
            if (time < 0f)
                return;

            if (sounds != null)
            {
                sounds.Card();
                sounds = null;
            }

            float t = Mathf.Clamp01(time / Seconds);
            float eased = 1f - (1f - t) * (1f - t);

            transform.localScale = size;
            transform.localPosition = Vector3.Lerp(from, to, eased) + Vector3.up * Mathf.Sin(t * Mathf.PI) * 1.2f;
            transform.localRotation = Quaternion.Euler(0, (1f - eased) * 360f, 0) * rotation;

            if (t >= 1f)
                Destroy(this);
        }
    }

    /// <summary>Keeps a sign readable from wherever the camera is.</summary>
    public sealed class FaceCamera : MonoBehaviour
    {
        public Camera view;

        private void LateUpdate()
        {
            if (view != null)
                transform.rotation = view.transform.rotation;
        }
    }
}
