using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace HoldEm
{
    /// <summary>Keeps a seated avatar moving: mostly at rest, now and then a look around.</summary>
    public sealed class AvatarIdle : MonoBehaviour
    {
        private const float Blend = 0.6f;

        /// <summary>The resting loop first, then anything done now and then.</summary>
        public AnimationClip[] clips;
        /// <summary>Where the resting pose holds the hands and hips, measured from the figure's feet.</summary>
        public Vector3 hands, hips;

        private PlayableGraph graph;
        private AnimationMixerPlayable mixer;
        private int current;
        private float left, fade;

        private void OnEnable()
        {
            graph = PlayableGraph.Create("Avatar idle");
            mixer = AnimationMixerPlayable.Create(graph, clips.Length);
            for (int i = 0; i < clips.Length; i++)
                graph.Connect(AnimationClipPlayable.Create(graph, clips[i]), 0, mixer, i);
            AnimationPlayableOutput.Create(graph, "Body", GetComponent<Animator>()).SetSourcePlayable(mixer);

            current = 0;
            mixer.SetInputWeight(0, 1f);
            // Start part way through, so that nobody moves in step with a neighbour.
            mixer.GetInput(0).SetTime(Random.value * clips[0].length);
            left = Random.Range(4f, 14f);
            fade = Blend;
            graph.Play();
        }

        private void Update()
        {
            left -= Time.deltaTime;
            if (left <= 0f && clips.Length > 1)
            {
                int next = current == 0 ? Random.Range(1, clips.Length) : 0;
                mixer.GetInput(next).SetTime(0);
                current = next;
                left = next == 0 ? Random.Range(8f, 20f) : clips[next].length - Blend;
                fade = 0f;
            }

            if (fade >= Blend)
                return;
            fade += Time.deltaTime;
            float step = Time.deltaTime / Blend;
            for (int i = 0; i < clips.Length; i++)
                mixer.SetInputWeight(i, Mathf.MoveTowards(mixer.GetInputWeight(i), i == current ? 1f : 0f, step));
        }

        private void OnDisable()
        {
            if (graph.IsValid())
                graph.Destroy();
        }
    }
}
