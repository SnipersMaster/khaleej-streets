// Nights out: how much the hero has had to drink and what it does.
// `drunk` runs from 0 (sober) to 1 (about 0.2% blood alcohol). A drink adds 0.10–0.16 and the body clears
// about 0.075 an in-game hour, so a big night takes hours to wear off. Waiting it out or a Taws'eel ride home
// are the only cures: coffee and water don't sober you up.
// Effects: the camera sways, you stagger on foot, steering lags and wanders at the wheel. Patrols that see
// you weaving pull you over for drink driving, and the Gulf has zero tolerance for it: a big fine, a night
// in the cells and a licence suspension. Past 1.0 you pass out.
using UnityEngine;

namespace Khaleej
{
    public class NightLife
    {
        public float drunk;          // 0..1+
        public float smoke;          // shisha haze, wears off in minutes (slightly lightheaded, no driving effect)
        public bool dwi;             // the current police trouble is for drink driving
        float steerLag, wobT, warnT, footPh;
        GameManager G => GameManager.I;

        public const float PerGameHour = .075f;
        public const float Legal = .02f;    // UAE, Saudi, Kuwait and Qatar: zero tolerance in practice
        public bool Tipsy => drunk > .12f;
        public bool Impaired => drunk > .3f;
        public string Stage => drunk < .05f ? "Sober" : drunk < .2f ? "Tipsy" : drunk < .4f ? "Merry" : drunk < .6f ? "Drunk" : drunk < .85f ? "Very drunk" : "Wasted";

        public void Drink(float units, string what)
        {
            drunk += units;
            if (drunk >= 1.02f) { drunk = 0; G.Later(.4f, () => G.life.Fail("You passed out", "Too much to drink · hospital bill $300", 300, "hospital")); }
        }

        public void Tick(float dt)
        {
            // the body clears alcohol at a steady rate (one in-game hour is DayNight.DayLength / 24 seconds)
            float hour = DayNight.DayLength / 24f;
            if (drunk > 0) drunk = Mathf.Max(0, drunk - PerGameHour / hour * dt);
            if (smoke > 0) smoke = Mathf.Max(0, smoke - dt / 240f);
            if (drunk <= 0) dwi = false;
            wobT += dt;

            // staggering on foot
            var p = G.player;
            if (G.playerCar == null && Impaired && p.moving && !G.activities.TakesOver && !G.scene.Active)
            {
                footPh += dt * (1.3f + drunk);
                float side = Mathf.Sin(footPh) * .55f + Mathf.Sin(footPh * 2.7f) * .25f, k = (drunk - .25f) * 1.6f * dt;
                float nx = p.x - Mathf.Sin(p.a) * side * k, nz = p.z + Mathf.Cos(p.a) * side * k;
                if (World.TAt(nx, nz) != World.SEA) { float vx = 0, vz = 0; p.x = nx; p.z = nz; World.CollideB(ref p.x, ref p.z, ref vx, ref vz, false, .5f, p.ey); }
            }

            // a word of warning when you get behind the wheel
            if (warnT > 0) warnT -= dt;
            if (G.playerCar != null && drunk > Legal && warnT <= 0 && !G.tawseel.Riding)
            {
                warnT = 90;
                G.Toast("You've been drinking", Stage + " · drink driving means a $5,000 fine, a night in the cells and no licence for a week · take a Taws'eel instead");
            }
        }

        /// Steering through a drunk driver's hands: the input lags and drifts.
        public float Steer(float steer, float dt)
        {
            if (drunk < .05f) { steerLag = steer; return steer; }
            float lag = Mathf.Lerp(14, 2.2f, Mathf.Clamp01(drunk));
            steerLag += (steer - steerLag) * Mathf.Min(1, dt * lag);
            float drift = (Mathf.Sin(wobT * .9f) * .6f + Mathf.Sin(wobT * 2.3f + 1) * .4f) * Mathf.Clamp01(drunk - .1f) * .35f;
            return Mathf.Clamp(steerLag + drift, -1, 1);
        }

        /// The world sways: a slow roll, a breathing field of view and a slight drift of the view.
        public void CamFx(Camera cam, float dt)
        {
            float k = Mathf.Clamp01(drunk * 1.2f) + Mathf.Clamp01(smoke) * .12f; if (k < .02f || cam == null) return;
            var tr = cam.transform;
            float roll = (Mathf.Sin(wobT * .7f) * 3.2f + Mathf.Sin(wobT * 1.9f) * 1.1f) * k;
            float yaw = Mathf.Sin(wobT * .53f + 2) * 1.6f * k, pitch = Mathf.Sin(wobT * .81f) * 1.1f * k;
            tr.rotation = tr.rotation * Quaternion.Euler(pitch, yaw, roll);
            cam.fieldOfView += Mathf.Sin(wobT * 1.3f) * 2.5f * k;
        }

        /// Called by the traffic police when a patrol is close: weaving at speed gets you pulled over.
        public bool Noticed(float copDist, float kmh)
        {
            if (drunk <= Legal || kmh < 15) return false;
            float see = copDist < 25 ? 1 : copDist < 45 ? .5f : 0;
            return see > 0 && Random.value < see * Mathf.Clamp01(drunk * 2) * .02f;   // checked every frame
        }

        /// Arrested for drink driving: the Gulf's penalties on top of the normal fine.
        public void Arrested()
        {
            if (!dwi) return;
            dwi = false; drunk = 0;
            int fine = Mathf.Min(G.money, 5000); G.money -= fine; if (fine > 0) G.phone.AddTxn(-fine, "Court fine · drink driving");
            G.law.suspendTo = G.phone.dayN + 7; G.law.record.Insert(0, "Day " + G.phone.dayN + " · Drink driving · $5000 · licence suspended 7 days");
            G.Later(3.5f, () => G.hud.Notify(TrafficLaw.Shurta, "Drink driving: court fine $5,000, a night in the cells and your licence is suspended for 7 days.", null));
        }

        public void Clear() { drunk = 0; smoke = 0; dwi = false; }
    }
}
