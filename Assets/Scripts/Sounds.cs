using System;
using System.Collections;
using UnityEngine;

namespace HoldEm
{
    /// <summary>Card and chip sounds, built from scratch so there are no audio files to ship.</summary>
    public sealed class Sounds : MonoBehaviour
    {
        private const int Rate = 44100;

        private AudioSource speaker;
        private AudioClip[] cards, chips;
        private System.Random random;

        /// <summary>How many of each have been asked for.</summary>
        public int CardCount { get; private set; }
        public int ChipCount { get; private set; }
        public int FanfareCount { get; private set; }

        public AudioClip CardClip => cards[0];
        public AudioClip ChipClip => chips[0];

        private void Awake()
        {
            random = new System.Random(1);
            speaker = gameObject.AddComponent<AudioSource>();
            speaker.playOnAwake = false;

            // A few versions of each, so repeats do not sound mechanical.
            cards = new AudioClip[3];
            chips = new AudioClip[3];
            for (int i = 0; i < 3; i++)
            {
                cards[i] = MakeCard("card" + i);
                chips[i] = MakeChip("chip" + i, 0.9f + i * 0.1f);
            }

            cards = Recorded("card", cards);
            chips = Recorded("chip", chips);
        }

        /// <summary>
        /// Recordings in Assets/Resources/Sounds whose names start with "card" or "chip"
        /// are used in place of the generated sounds.
        /// </summary>
        private static AudioClip[] Recorded(string prefix, AudioClip[] otherwise)
        {
            AudioClip[] found = Array.FindAll(Resources.LoadAll<AudioClip>("Sounds"),
                c => c.name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
            return found.Length > 0 ? found : otherwise;
        }

        public void Card()
        {
            CardCount++;
            speaker.PlayOneShot(cards[random.Next(cards.Length)], 0.5f);
        }

        /// <summary>A rising four-note tune for a big win.</summary>
        public void Fanfare()
        {
            FanfareCount++;
            float[] notes = { 523.25f, 659.25f, 783.99f, 1046.5f };
            var samples = new float[(int)(Rate * 0.9f)];

            for (int n = 0; n < notes.Length; n++)
            {
                int first = (int)(n * 0.14f * Rate);
                for (int i = first; i < samples.Length; i++)
                {
                    float t = (i - first) / (float)Rate;
                    float tone = Mathf.Sin(2f * Mathf.PI * notes[n] * t) + 0.3f * Mathf.Sin(4f * Mathf.PI * notes[n] * t);
                    samples[i] += tone * 0.17f * Mathf.Min(1f, t * 200f) * (float)Math.Exp(-t * 5f);
                }
            }

            speaker.PlayOneShot(Clip("fanfare", samples), 0.6f);
        }

        /// <summary>One or more chips clattering down, a moment apart.</summary>
        public void Chips(int count)
        {
            StartCoroutine(Clatter(count));
        }

        private IEnumerator Clatter(int count)
        {
            for (int i = 0; i < count; i++)
            {
                ChipCount++;
                speaker.PlayOneShot(chips[random.Next(chips.Length)], 0.45f);
                yield return new WaitForSeconds(0.055f + (float)random.NextDouble() * 0.04f);
            }
        }

        /// <summary>A card off the deck: a flick, a papery slide, then a soft slap on felt.</summary>
        private AudioClip MakeCard(string clipName)
        {
            var samples = new float[(int)(Rate * 0.2f)];
            float length = 0.11f + (float)random.NextDouble() * 0.03f;
            float previous = 0f, smooth = 0f, grain = 1f;

            for (int i = 0; i < samples.Length; i++)
            {
                float t = i / (float)Rate;
                float noise = Noise();

                // The difference between neighbouring samples keeps the crisp, papery part.
                float crisp = noise - previous;
                previous = noise;
                smooth += (crisp - smooth) * 0.55f;

                // Paper catches and releases, so the level jitters every few milliseconds.
                if (i % 130 == 0)
                    grain = 0.45f + (float)random.NextDouble() * 0.55f;

                if (t < length)
                    samples[i] += smooth * grain * Mathf.Sin(Mathf.PI * t / length) * 0.45f;

                // The flick as it leaves the deck.
                samples[i] += crisp * (float)Math.Exp(-t * 650f) * 0.6f;
            }

            int landing = (int)(length * Rate);
            float thud = 0f;
            for (int i = landing; i < samples.Length; i++)
            {
                float t = (i - landing) / (float)Rate;
                thud += (Noise() - thud) * 0.18f;
                samples[i] += thud * (float)Math.Exp(-t * 90f) * 1.6f;
            }

            return Clip(clipName, Level(samples, 0.6f));
        }

        /// <summary>
        /// Clay chips knocking together: a few uneven knocks, each a burst of noise ringing
        /// briefly at several unrelated pitches.
        /// </summary>
        private AudioClip MakeChip(string clipName, float tune)
        {
            var samples = new float[(int)(Rate * 0.14f)];
            float start = 0f;

            for (int knock = 0; knock < 3; knock++)
            {
                float loud = knock == 0 ? 1f : 0.55f / knock;
                float shift = tune * (0.96f + (float)random.NextDouble() * 0.08f);

                Ring(samples, start, 1150f * shift, 260f, 0.7f * loud);
                Ring(samples, start, 2630f * shift, 330f, 1.0f * loud);
                Ring(samples, start, 4170f * shift, 420f, 0.6f * loud);
                Ring(samples, start, 6350f * shift, 600f, 0.35f * loud);

                // The hard edge of the hit.
                int first = (int)(start * Rate);
                for (int i = first; i < Math.Min(samples.Length, first + 60); i++)
                    samples[i] += Noise() * (1f - (i - first) / 60f) * 0.5f * loud;

                start += 0.011f + (float)random.NextDouble() * 0.022f;
            }

            return Clip(clipName, Level(samples, 0.75f));
        }

        private void Ring(float[] samples, float start, float pitch, float fade, float loud)
        {
            int first = (int)(start * Rate);
            float phase = (float)random.NextDouble() * 6.28f;

            for (int i = first; i < samples.Length; i++)
            {
                float t = (i - first) / (float)Rate;

                // A little noise in the ring stops it sounding like a bell.
                samples[i] += (Mathf.Sin(2f * Mathf.PI * pitch * t + phase) + Noise() * 0.35f)
                              * (float)Math.Exp(-t * fade) * loud;
            }
        }

        private float Noise() => (float)random.NextDouble() * 2f - 1f;

        /// <summary>Scales a sound so its loudest point is as asked.</summary>
        private static float[] Level(float[] samples, float peak)
        {
            float loudest = 0.0001f;
            foreach (float sample in samples)
                loudest = Math.Max(loudest, Math.Abs(sample));
            for (int i = 0; i < samples.Length; i++)
                samples[i] *= peak / loudest;
            return samples;
        }

        private static AudioClip Clip(string clipName, float[] samples)
        {
            AudioClip clip = AudioClip.Create(clipName, samples.Length, 1, Rate, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
