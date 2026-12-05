// Plays the baked clips of the realistic animal models (Walk / Run / Idle / Graze / Survey / Gallop ...).
// The clips come in through glTFast as legacy Animation clips; names may carry a prefix, so they are matched by suffix.
using UnityEngine;

namespace Khaleej
{
    public static class AnimalAnim
    {
        /// The Animation on a freshly instantiated model, with every clip set to loop. Null for models without clips.
        public static Animation Setup(Transform t)
        {
            if (t == null) return null; var an = t.GetComponentInChildren<Animation>(); if (an == null) return null;
            foreach (AnimationState st in an) st.wrapMode = WrapMode.Loop;
            an.cullingType = AnimationCullingType.BasedOnRenderers;
            return an;
        }
        /// Start the idle clip (if any) on a freshly placed figure, at a random phase so crowds do not move in step.
        public static Animation Idle(Transform t)
        {
            var an = Setup(t); if (an == null) return null; Play(an, "Idle", 1, 0);
            foreach (AnimationState st in an) st.normalizedTime = Random.value; return an;
        }
        public static bool Has(Animation an, string clip)
        {
            if (an == null) return false; foreach (AnimationState st in an) if (st.name.EndsWith(clip, System.StringComparison.OrdinalIgnoreCase)) return true; return false;
        }
        /// Cross-fade to the clip whose name ends with `clip` (if it is not already the one playing) and set its speed.
        public static void Play(Animation an, string clip, float speed = 1, float fade = .25f)
        {
            if (an == null) return;
            foreach (AnimationState st in an)
                if (st.name.EndsWith(clip, System.StringComparison.OrdinalIgnoreCase))
                {
                    if (!an.IsPlaying(st.name) || st.weight < .99f) an.CrossFade(st.name, fade);
                    st.speed = speed; return;
                }
        }
    }
}
