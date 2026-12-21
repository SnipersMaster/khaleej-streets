// Health, hunger, weight, food, hospitals, passing out and arrests (port of hurt, passOut, fail,
// heal, buyFood, eat, applyMealItem, hungerTick).
using UnityEngine;

namespace Khaleej
{
    public class Life
    {
        public float hp = 100, hunger = 80, weight, fit, hurtT;
        /// Strength (punch power, built at the gym and in fights) and sprint stamina (how long you can run flat out;
        /// fitness makes it last longer). Out of stamina you are winded and can only jog until it is back to 30%.
        public float strength, stamina = 100; public bool Winded;
        public float SprintSecs => 12 + fit * .25f;
        /// Real seconds for a full food / energy bar to run out at a walking pace, and a game hour in real seconds.
        public const float FullBarSecs = 2700; public static float GameHour => DayNight.DayLength / 24f;
        int hungerWarn;
        public FoodData nearFood; public PointData nearHosp;
        float respawnAt = -1; string respawnWhere, respawnTitle;
        GameManager G => GameManager.I;

        public void Hurt(float n, string why)
        {
            if (n <= 0 || G.lockT > 0) return;
            hp = Mathf.Max(0, hp - n); hurtT = .6f;
            if (hp <= 0) PassOut(why);
        }

        void PassOut(string why)
        {
            hp = 0; if (G.playerCar != null) G.ExitCar(true);
            if (why == "shot") { Fail("Shot down by the police", "Hospital bill $600", 600, "hospital"); return; }
            Fail(why == "accident" ? "Badly hurt in an accident" : "You passed out", "Hospital bill $300", 300, "hospital");
        }

        public void Fail(string title, string sub, int cost, string where)
        {
            if (title == "Car destroyed") { where = "hospital"; hp = Mathf.Min(hp, 60); }
            G.money = Mathf.Max(0, G.money - cost);
            if (cost > 0) G.phone.AddTxn(-cost, title == "Arrested" ? "Police fine" : "Hospital bill");
            G.police.Clear(G);                                     // also drops a pending witness call, so no stars right after the hospital
            if (G.playerCar != null) G.ExitCar(true);              // e.g. passing out drunk at the wheel: you wake up at the hospital, not still driving
            // leave whatever you were doing: shops, garage, camp, café, a taxi ride, being knocked down
            if (G.tawseel.Active) G.tawseel.Clear();
            if (G.shops.open != null) G.shops.Close(); if (G.garage.open) G.garage.Close(); if (G.camp.open) G.camp.Close();
            if (G.hud.CafeOpen) G.hud.CloseCafe(); if (G.scene.Active) G.scene.End(); G.knockT = 0;
            if (G.phone.open && G.phone.inCall == null) G.phone.Close();
            if (G.jobs.mission != null) { G.jobs.FinishJob(false, ""); sub += " · job failed"; }
            if (G.activities.act != null) G.activities.Fail("Activity abandoned", "");   // a dune climb or mini-game must not carry on after the hospital
            G.BigMsg(title, sub, 2.6f);
            respawnAt = G.tSec + 1.5f; respawnWhere = where; respawnTitle = title;
        }

        void Respawn()
        {
            var p = G.Focus; PointData H = null;
            if (respawnWhere == "hospital") { float bd = 1e18f; foreach (var h in Content.Life.hosp) { float d = Rng.Dist(h.x, h.z, p.x, p.y); if (d < bd) { bd = d; H = h; } } }
            if (H != null)
            {
                G.player.x = H.x; G.player.z = H.z;
                if (hunger < 40) hunger = 60;
                hp = Mathf.Max(hp, respawnTitle == "You passed out" ? 100 : 60);
                if (respawnTitle == "You passed out" || respawnTitle == "You collapsed from hunger") hp = 100;
            }
            else
            {
                CityData best = null; float bd = 1e18f;
                foreach (var c in GameData.W.cities) { float cx = (c.x0 + c.x1) / 2f * World.TS, cz = (c.y0 + c.y1) / 2f * World.TS, d = (cx - p.x) * (cx - p.x) + (cz - p.y) * (cz - p.y); if (d < bd) { bd = d; best = c; } }
                var r = World.NearestRoad((best.x0 + best.x1) / 2f * World.TS, (best.y0 + best.y1) / 2f * World.TS);
                G.player.x = r.x; G.player.z = r.y;
            }
            G.police.Clear(G);
        }

        public void Tick(float dt)
        {
            if (respawnAt >= 0 && G.tSec >= respawnAt) { respawnAt = -1; Respawn(); }
            // hunger
            bool sprint = (GameInput.Held(Btn.Sprint) || GameInput.Held(Btn.Brake)) && G.playerCar == null;
            float rate = (G.playerCar != null ? .8f : 1f) * (sprint ? 2 : 1) / 27f * (1 - fit * .003f);
            hunger = Mathf.Max(0, hunger - rate * dt);
            if (hunger < 25 && hungerWarn < 1) { hungerWarn = 1; G.Toast("You are getting hungry", "Grab karak, coffee or a shawarma"); }
            if (hunger < 10 && hungerWarn < 2) { hungerWarn = 2; G.Toast("You are starving!", "Eat something or you will collapse"); }
            if (hunger <= 0 && G.lockT <= 0)
            {
                hp = Mathf.Max(0, hp - dt * .6f); hurtT = Mathf.Max(hurtT, .15f);
                if (hp <= 0) { hp = 0; if (G.playerCar != null) G.ExitCar(true); Fail("You collapsed from hunger", "Hospital bill $300", 300, "hospital"); }
            }
            if (hunger > 30) hungerWarn = 0;
            // sprint stamina
            bool sprinting = G.playerCar == null && G.player.running && G.player.moving;
            if (sprinting) stamina = Mathf.Max(0, stamina - dt * 100 / SprintSecs);
            else stamina = Mathf.Min(100, stamina + dt * (G.player.moving ? 9 : 16) * (hunger < 10 ? .5f : 1));
            if (stamina <= 0 && !Winded) { Winded = true; G.Toast("Out of breath", "Walk it off for a moment · fitness from the gym lets you sprint longer"); }
            if (Winded && stamina >= 30) Winded = false;
            if (hp < 30 && hunger > 10) hp = Mathf.Min(30, hp + dt * .15f);
            if (hurtT > 0) hurtT -= dt;

            // nearby food and hospitals
            var p = G.Focus; bool inC = G.playerCar != null; float sp = inC ? G.playerCar.Speed : 0;
            nearFood = null; nearHosp = null;
            if (!inC || sp < 1.5f)
            {
                foreach (var f in Content.Life.food) if (Rng.Dist(f.x, f.z, p.x, p.y) < (inC ? 9 : 3.6f)) { nearFood = f; break; }
                foreach (var h in Content.Life.hosp) if (Rng.Dist(h.x, h.z, p.x, p.y) < 8) { nearHosp = h; break; }
            }
        }

        public int HealCost => Mathf.CeilToInt((100 - hp) * 3);

        public void Heal()
        {
            if (nearHosp == null) return; int cost = HealCost;
            if (cost <= 0) { G.Toast("You are in good health", null); return; }
            if (G.money < cost) { G.Toast("Not enough money", "Treatment costs $" + cost); return; }
            G.money -= cost; G.phone.AddTxn(-cost, "Hospital treatment"); hp = 100; G.Toast("Treated and discharged", "Health 100%");
        }

        /// Drive-through: food brought to your window.
        public void BuyFood(FoodData f)
        {
            var F = Content.Food[f.k];
            if (G.money < F.price) { G.Toast("Not enough money", null); return; }
            G.money -= F.price; G.phone.AddTxn(-F.price, F.item + " at " + F.n); G.daily.Drink(F.item);
            string before = Content.WeightStage(weight); float extra = Eat(f.k);
            float hpGain = Mathf.Min(100 - hp, Mathf.Round(F.hp * .6f)); hp += hpGain;
            string pre = G.playerCar != null ? "Brought to your window: " : "";
            if (extra > 0)
            {
                weight = Mathf.Min(100, weight + extra * .3f + .5f); string after = Content.WeightStage(weight);
                G.Toast(pre + F.item, (extra >= Content.FoodHunger[f.k] ? "You were not hungry" : "You ate more than you needed") + " · weight up" + (after != before ? " · now " + after : ""));
            }
            else G.Toast(pre + F.item, "Hunger " + Mathf.RoundToInt(hunger) + "%" + (hpGain > 0 ? " · +" + hpGain + " health" : ""));
        }

        float Eat(string k) { float add = Content.FoodHunger[k], room = 100 - hunger, used = Mathf.Min(room, add); hunger += used; return add - used; }

        /// A menu item from a café or a Lugma delivery.
        public void ApplyMeal(Content.MenuItem m, string pre)
        {
            G.daily.Drink(m.name);
            string before = Content.WeightStage(weight); float used = Mathf.Min(100 - hunger, m.fill), extra = m.fill - used; hunger += used;
            float g = Mathf.Min(100 - hp, m.hp); hp += g;
            if (extra > 0) { weight = Mathf.Min(100, weight + extra * .3f + .5f); string after = Content.WeightStage(weight); G.Toast((pre ?? "") + m.name, "You were not hungry · weight up" + (after != before ? " · now " + after : "")); }
            else G.Toast((pre ?? "") + m.name, "Hunger " + Mathf.RoundToInt(hunger) + "%" + (g > 0 ? " · +" + g + " health" : ""));
        }

        public void OrderAtCafe(FoodData f, Content.MenuItem m)
        {
            if (G.money < m.price) { G.Toast("Not enough money", null); return; }
            G.money -= m.price; G.phone.AddTxn(-m.price, m.name + " at " + Content.Food[f.k].n);
            if (G.scene.Active) { G.hud.HideCafe(); G.scene.Eat(3.6f, () => { ApplyMeal(m, "Delicious: "); if (G.scene.Active) G.hud.OpenCafe(f, G); }); }
            else ApplyMeal(m, "Delicious: ");
        }

        public void WalkBurn(float sp, bool run, float dt) { weight = Mathf.Max(0, weight - sp * dt * (run ? .0045f : .0022f)); }
    }
}
