using System;
using System.Collections;
using UnityEngine;

namespace HoldEm
{
    /// <summary>Card, chip, winning and losing sounds, built from scratch so there are no audio files to ship.</summary>
    public sealed class Sounds : MonoBehaviour
    {
        private const int Rate = 44100;

        private AudioSource speaker;
        private AudioClip[] cards, chips, tunes, cheers, sadTunes, awws;
        private System.Random random;

        /// <summary>How many of each have been asked for.</summary>
        public int CardCount { get; private set; }
        public int ChipCount { get; private set; }
        public int FanfareCount { get; private set; }
        public int CheerCount { get; private set; }
        public int LoseCount { get; private set; }

        public AudioClip CardClip => cards[0];
        public AudioClip ChipClip => chips[0];
        public AudioClip TuneClip => tunes[0];
        public AudioClip CheerClip => cheers[0];
        public AudioClip SadClip => sadTunes[0];
        public AudioClip AwwClip => awws[0];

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
            tunes = Recorded("music", new[] { MakeTune() });
            cheers = Recorded("cheer", new[] { MakeCheer() });
            sadTunes = Recorded("sad", new[] { MakeSadTune() });
            awws = Recorded("aww", new[] { MakeAww() });
        }

        /// <summary>
        /// Recordings in Assets/Resources/Sounds whose names start with "card", "chip",
        /// "music", "cheer", "sad" or "aww" are used in place of the generated sounds.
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

        /// <summary>Music and a cheering crowd for a winning hand; more of both for winning the table.</summary>
        public void Win(bool wholeTable)
        {
            FanfareCount++;
            CheerCount++;
            speaker.PlayOneShot(tunes[random.Next(tunes.Length)], wholeTable ? 0.75f : 0.55f);
            speaker.PlayOneShot(cheers[random.Next(cheers.Length)], wholeTable ? 0.9f : 0.6f);
            if (wholeTable)
                StartCoroutine(Encore());
        }

        private IEnumerator Encore()
        {
            yield return new WaitForSeconds(1.8f);
            CheerCount++;
            speaker.PlayOneShot(cheers[random.Next(cheers.Length)], 0.9f);
        }

        /// <summary>A short brassy tune: a climb up the chord, then the whole chord held over a bass note.</summary>
        private AudioClip MakeTune()
        {
            var samples = new float[(int)(Rate * 2.6f)];

            // Pitch, when it starts, how long it lasts.
            float[,] notes =
            {
                { 523.25f, 0.00f, 0.16f }, { 659.25f, 0.15f, 0.16f }, { 783.99f, 0.30f, 0.16f },
                { 1046.5f, 0.45f, 0.35f }, { 783.99f, 0.82f, 0.18f },
                { 1046.5f, 1.02f, 1.50f }, { 783.99f, 1.02f, 1.50f }, { 659.25f, 1.02f, 1.50f },
                { 130.81f, 0.00f, 0.90f }, { 196.00f, 0.82f, 0.20f }, { 130.81f, 1.02f, 1.50f }
            };

            for (int n = 0; n < notes.GetLength(0); n++)
            {
                float pitch = notes[n, 0], length = notes[n, 2];
                int first = (int)(notes[n, 1] * Rate);
                int end = Math.Min(samples.Length, first + (int)(length * Rate));

                for (int i = first; i < end; i++)
                {
                    float t = (i - first) / (float)Rate;
                    float turn = 2f * Mathf.PI * pitch * t + (t > 0.25f ? 0.5f * Mathf.Sin(34f * t) : 0f); // vibrato
                    float tone = Mathf.Sin(turn) + 0.5f * Mathf.Sin(2f * turn) + 0.33f * Mathf.Sin(3f * turn) + 0.2f * Mathf.Sin(4f * turn);
                    float shape = Mathf.Min(1f, t * 60f) * Mathf.Min(1f, (length - t) * 8f) * (1f - 0.35f * t / length);
                    samples[i] += tone * shape;
                }
            }

            return Clip("tune", Level(samples, 0.6f));
        }

        /// <summary>A crowd: voices shouting "yeah" a moment apart, a roar behind them and clapping.</summary>
        private AudioClip MakeCheer()
        {
            var samples = new float[(int)(Rate * 2.8f)];

            for (int voice = 0; voice < 18; voice++)
            {
                float start = (float)random.NextDouble() * 0.35f;
                float length = 1.0f + (float)random.NextDouble() * 1.1f;
                float pitch = 170f + (float)random.NextDouble() * 230f;
                float mouth = 0.85f + (float)random.NextDouble() * 0.3f;
                float wobble = 20f + (float)random.NextDouble() * 15f;

                // The overtones near the shape of an open mouth are the loud ones.
                var loud = new float[10];
                for (int k = 0; k < loud.Length; k++)
                {
                    float f = pitch * (k + 1);
                    loud[k] = (Bump(f, 700f * mouth, 220f) + 0.7f * Bump(f, 1500f * mouth, 300f) + 0.25f * Bump(f, 2700f * mouth, 500f) + 0.05f) / (1f + k * 0.15f);
                }

                int first = (int)(start * Rate);
                int end = Math.Min(samples.Length, first + (int)(length * Rate));
                float turn = 0f;
                for (int i = first; i < end; i++)
                {
                    float t = (i - first) / (float)Rate, along = t / length;
                    // The voice swoops up and then sags.
                    float now = pitch * (0.85f + 0.4f * Mathf.Sin(Mathf.PI * Mathf.Min(1f, along * 1.2f))) * (1f + 0.02f * Mathf.Sin(wobble * t));
                    turn += 2f * Mathf.PI * now / Rate;

                    float tone = 0f;
                    for (int k = 0; k < loud.Length; k++)
                        tone += loud[k] * Mathf.Sin(turn * (k + 1));
                    samples[i] += tone * Mathf.Min(1f, t * 12f) * Mathf.Min(1f, (length - t) * 3f) * 0.12f;
                }
            }

            // The roar of everyone too far off to pick out.
            float low = 0f, lower = 0f;
            for (int i = 0; i < samples.Length; i++)
            {
                float t = i / (float)Rate, noise = Noise();
                low += (noise - low) * 0.25f;
                lower += (noise - lower) * 0.05f;
                samples[i] += (low - lower) * Mathf.Min(1f, t * 4f) * Mathf.Min(1f, (2.8f - t) * 1.2f) * 0.7f;
            }

            for (int clap = 0; clap < 130; clap++)
            {
                int first = (int)((0.15f + (float)random.NextDouble() * 2.45f) * Rate);
                float size = 0.2f + (float)random.NextDouble() * 0.5f, soft = 0f;
                for (int i = first; i < Math.Min(samples.Length, first + 900); i++)
                {
                    float noise = Noise();
                    soft += (noise - soft) * 0.35f;
                    samples[i] += (noise - soft) * (float)Math.Exp(-(i - first) / 160f) * size;
                }
            }

            return Clip("cheer", Level(samples, 0.7f));
        }

        /// <summary>A sad tune and a sympathetic "aww" for a losing hand.</summary>
        public void Lose()
        {
            LoseCount++;
            speaker.PlayOneShot(sadTunes[random.Next(sadTunes.Length)], 0.5f);
            speaker.PlayOneShot(awws[random.Next(awws.Length)], 0.6f);
        }

        /// <summary>The falling "wah, wah, wah, waaah" of a muted trombone.</summary>
        private AudioClip MakeSadTune()
        {
            var samples = new float[(int)(Rate * 2.6f)];
            float[] pitches = { 293.66f, 277.18f, 261.63f, 246.94f };
            float[] starts = { 0f, 0.42f, 0.84f, 1.26f };
            float[] lengths = { 0.36f, 0.36f, 0.36f, 1.3f };

            for (int n = 0; n < pitches.Length; n++)
            {
                int first = (int)(starts[n] * Rate);
                int end = Math.Min(samples.Length, first + (int)(lengths[n] * Rate));
                float turn = 0f;
                for (int i = first; i < end; i++)
                {
                    float t = (i - first) / (float)Rate;
                    // The last note wobbles and droops.
                    float droop = n == 3 ? 1f - 0.05f * t + 0.015f * Mathf.Sin(32f * t) * Mathf.Min(1f, t * 3f) : 1f;
                    turn += 2f * Mathf.PI * pitches[n] * droop / Rate;

                    // The mute opens and closes: the "wah".
                    float open = Mathf.Sin(Mathf.PI * Mathf.Min(1f, t / 0.36f));
                    if (n == 3)
                        open = Mathf.Max(open, 0.5f);
                    float tone = Mathf.Sin(turn);
                    for (int k = 2; k <= 7; k++)
                        tone += Mathf.Sin(turn * k) * (0.25f + open) / k;
                    samples[i] += tone * Mathf.Min(1f, t * 30f) * Mathf.Min(1f, (lengths[n] - t) * 6f);
                }
            }

            return Clip("sad", Level(samples, 0.6f));
        }

        /// <summary>A crowd saying "aww": rounded voices that start together and slide downwards.</summary>
        private AudioClip MakeAww()
        {
            var samples = new float[(int)(Rate * 1.8f)];

            for (int voice = 0; voice < 16; voice++)
            {
                float start = (float)random.NextDouble() * 0.15f;
                float length = 1.1f + (float)random.NextDouble() * 0.5f;
                float pitch = 150f + (float)random.NextDouble() * 200f;
                float mouth = 0.9f + (float)random.NextDouble() * 0.2f;

                var loud = new float[10];
                for (int k = 0; k < loud.Length; k++)
                {
                    float f = pitch * (k + 1);
                    loud[k] = (Bump(f, 570f * mouth, 180f) + 0.6f * Bump(f, 850f * mouth, 200f) + 0.1f * Bump(f, 2500f * mouth, 500f) + 0.03f) / (1f + k * 0.2f);
                }

                int first = (int)(start * Rate);
                int end = Math.Min(samples.Length, first + (int)(length * Rate));
                float turn = 0f;
                for (int i = first; i < end; i++)
                {
                    float t = (i - first) / (float)Rate, along = t / length;
                    turn += 2f * Mathf.PI * pitch * (1.1f - 0.35f * along * along) / Rate;

                    float tone = 0f;
                    for (int k = 0; k < loud.Length; k++)
                        tone += loud[k] * Mathf.Sin(turn * (k + 1));
                    samples[i] += tone * Mathf.Min(1f, t * 7f) * Mathf.Min(1f, (length - t) * 2.5f);
                }
            }

            return Clip("aww", Level(samples, 0.65f));
        }

        private static float Bump(float pitch, float centre, float width)
        {
            float away = (pitch - centre) / width;
            return (float)Math.Exp(-away * away);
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
