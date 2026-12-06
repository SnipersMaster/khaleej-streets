// Volume and outside-the-car muffling for the radio DJ's voice (the second audio source of RadioPlayer).
using UnityEngine;

namespace Khaleej
{
    public class RadioVoiceBus : MonoBehaviour
    {
        public RadioPlayer owner;
        readonly RadioPlayer.Bus bus = new RadioPlayer.Bus();
        int rate = 48000;

        void Awake() { rate = AudioSettings.outputSampleRate; }

        void OnAudioFilterRead(float[] data, int ch)
        {
            var o = owner; if (o == null) return;
            bus.Process(data, ch, o.VoiceGain, o.Cut, rate);
        }
    }
}
