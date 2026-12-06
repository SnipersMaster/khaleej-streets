# Khaleej Streets for Unity

This is a native Unity 6 port of the Khaleej Streets web game, set up for the Universal Render Pipeline (URP).

It contains the game's own data, so the Unity version matches the web version:

- **The map:** the whole Gulf map, built from the web game's own world (the same tiles, roads, buildings, palms and coast).
- **Landmarks:** 131 of them across Saudi Arabia, Kuwait, Bahrain, Qatar, the UAE and Oman, including your 20 forts and palaces.
- **Walk-through landmarks:** the newer landmarks are built with room to explore on foot: courtyards, terraces, steps and rooms you can walk into. A landmark can list visitor spots in world.json ("spots"), and most of its tourists gather there.
- **Sea:** open water has rolling waves from the "Water Animation" model by Artise1 (Sketchfab, CC BY 4.0). Its 100 m wave loop is baked into Resources/World/water_waves.bytes and played on a grid that follows the camera, with its water texture on the whole sea. Waves stay calm within 40 m of coasts, landmarks, decks and islands. The grid is off on Low graphics.
- **Water towers:** one stands just outside each city: "Water Tower Water Tanker" by Mehdi Shahsavan (Sketchfab, CC BY 4.0). It is solid, so nobody walks or drives through it.
- **Vehicles:** all 33 vehicle types, including your Sketchfab cars, trucks and six 4x4s.
- **The character:** the X Bot model with its idle, walk and run animations.

## Opening it

1. Install **Unity 6** (6000.0 LTS) from Unity Hub. Add the Android, iOS and WebGL build modules if you want those builds.
2. Unzip, then in Unity Hub choose **Add > Add project from disk** and pick the `KhaleejStreets` folder.
   - If Hub asks about the editor version, choose your installed Unity 6 version.
3. Wait for the first import. It brings in about 300 models and takes a few minutes. Then the automatic setup runs:
   - It installs **glTFast**, the package that reads `.glb` files, if it is missing.
   - It creates and assigns a **URP** pipeline asset.
   - It re-imports the models for URP.
   - It creates the **Khaleej** scene and adds it to the build settings.
4. Press **Play**.

If something went wrong during the first import, use the **Khaleej** menu in the Unity menu bar:

- **Run project setup again**
- **Reimport all models**: use this if the models show up pink.
- **Open game scene**

**Using a Universal 3D project you already have:** copy `Assets/Khaleej` into its `Assets` folder. Then add the glTFast package by name in Window > Package Manager > + > Add package by name: `com.unity.cloud.gltfast`. The setup runs on its own.

## Controls (same as the web game)

| | PC | Phone / tablet |
|---|---|---|
| Walk / drive | WASD or arrow keys | left thumb (floating joystick) |
| Get in, carjack, break in, get out, bail out | E | Car button |
| Handbrake drift | Space | Brake (on foot: Run) |
| Sprint | Shift | Run, or push the joystick all the way |
| Phone | P (Backspace or Esc to put away) | Phone |
| Mirsal chats | J | Phone > Mirsal |
| Shops, food, hospital | F | Buy / Heal button |
| Vehicle work (taxi, bus, water truck, police) | Q | Work |
| Camera view | V or C | View |
| Map and GPS | M or Tab, or click the minimap | Map, or tap the minimap |
| Nitro | N | Nitro |
| Garage (when parked at Al-Khaleej Garage) | G | Garage |
| High-beam flash / VIP strobe | L / K | Flash / Strobe |
| Car radio: next station | R | |
| Release the falcon (drone hunt) | F | Act |
| Look around | mouse drag | drag on the right half |
| Menu | Esc | Menu |

## What is in the Unity version so far

**Batch 1:** the whole map, 84 landmarks, all vehicles with the web game's driving physics, traffic and traffic lights, the three cameras, day and night, the HUD, save and load, and phone, tablet and PC detection.

**Batch 2: the phone and the life systems**
- **Phone:** home screen with the six apps.
  - **Mirsal:** chats from Abu Fahad, Umm Saad, Khalid, Noura and Majid, with job offers to accept or decline.
  - **Calls:** call a contact to ask for work. Incoming calls ring and become missed calls, which the caller follows up in Mirsal.
  - **Map:** a GPS map where you pin a waypoint.
  - **Explore:** every landmark by city with its distance and a Go button.
  - **Lugma:** order food. A rider brings it to you.
  - **Wallet:** balance, earned and spent, and all transactions.
- **Jobs:** all the web game's job types. Offers come from Mirsal and calls:
  - delivery, heavy cargo (with a company truck), fragile cakes (bumps cost you)
  - client car pickup, VIP pickup, city tour with photo stops, passenger ride, street race with countdown and checkpoints
- **Vehicle work (Q):** taxi fares, water truck drops, bus routes, and police patrol where you chase and ram a suspect.
- **GPS:** a road route drawn as a blue line on the road and on the minimap and maps, with turn-by-turn directions.
- **Life:**
  - Hunger, health and weight, with the same rates and labels.
  - Karak, coffee and shawarma shops: a drive-through from the car, or a menu on foot.
  - Hospitals heal you, and if you pass out you wake up in the nearest one.
- **Police:** the 1–5 star wanted level.
  - Crimes: carjacking, stealing a police car, breaking into a car, hitting people or camels, ramming the police.
  - Witnesses, or reports by phone a few seconds later.
  - Chases that get harder with each star, interceptors at 3+ stars, losing the police, and arrest with a fine.
- **Pedestrians and camels:** people in thobes, abayas, work clothes and tourist outfits walk the pavements, and camels roam the desert.
  - They panic and run from fast cars and can be knocked down.
  - A carjacked driver is pulled out of the car.

**Batch 3: Al-Khaleej Garage**
- Repair, respray (a respray can lose the police), engine, tyres, armour, nitro, tint, neon, rims, spoiler, high-beam flasher and the Wasta VIP strobe.
- Every overland part for the 4x4s, fitted to each car's real shape, with the same fitting rules as the web game. You preview a part on the car before you buy it.

**Batch 4: shops, clothing and homes**
- **Zahi and Anaqa boutiques:** thobe cuts and fabrics, shemagh, ghutra and other headwear with agal and pattern colours, bishts (the full range at Anaqa only) and sunglasses. A new look can lose the police if none of them saw you go in.
- **Hemmah:** training tops, shorts and track pants, caps, trainers and gym equipment. You choose whether to keep the kit on when you leave.
- **Kashkha Barber:** six haircuts, a Khaleeji beard or a clean shave, tried in the mirror before you pay.
- **Rahhal:** izba and dome tents, rooftop tents, coffee and tea kits, stoves, grills, coolers, provisions and firewood, previewed on your car.
- **Khaleej Fit gyms:** tap-to-train workouts that burn weight and build fitness. The gym changes you into your kit.
- **Homes:** a mansion in every city. Save, sleep until morning or sunset, and keep a garage of cars to park, take out or swap.
- Everything you wear is put on the character: skinned garments, hair and beard, with the body hidden under the clothes.

**Batch 5: the living world**
- **Activities:** Tal'ah dune climb with its crowd of 4x4s, Tafheet drift trial with speed radars, late-night karak runs, Abu Jassim's chop-shop and the 350 km/h sleeper speed trap, Wadi flash-flood rescue, and the falconry camp (contraband stashes and drone hunts). Reputation grows as you complete them.
- **Camping:** park off-road with Rahhal gear, step out and press F. Brew gahwa, cook kabsa, grill, light a fire and rest until morning. Camping in cities, at landmarks or in the red reserves brings the police.
- **Safari camps:** two ready-made camps, each with a convoy of kitted-out 4x4s you can borrow.
- **Wildlife and sky:** flamingo and stork flocks, desert foxes, Arabian horse herds at the oases, airliners with nav lights and contrails, and two drifting cloud decks.
- **Street lamps** light the roads at night.
- **Car interior** in first-person view for the procedural cars: live speedometer and rev counter, a stereo showing the radio station and GPS, and a working rear-view mirror. The detailed cars use their own modelled interiors, as in the web game.
- **Sound:** the growl of the loud 4x4s and V8s, Sheilat drums at the Tal'ah dune and the cheat chime. All sound is synthesised, as in the web game.
- **Cheat codes:** dial a number on the Calls keypad, or text a wish to 7000 from Mirsal's new message box. The codes are the same as in the web game (see the cheat code sheet).

**Shop interiors:** entering Al-Khaleej Garage, Rahhal, Zahi, Anaqa, Hemmah, Kashkha, the gym, the cafés or a mansion now plays the web game's entry scene. The screen fades, you drive or walk in through the door, the camera makes its intro move, and then the menu opens. The rooms are exported from the web game:
- In the garage and Rahhal, the car turns on the turntable.
- In the boutiques, Hemmah and Kashkha, you stand on the mirror podium.
- In the gym, you train at the treadmill, weights, rowing machine or punch bag.
- In the cafés, you eat at the table after you order.
- In your mansion's garage, your stored cars are parked inside.

**Also added:**
- **Save slots:** the menu's Save and Load now open three save slots, plus the latest checkpoint, each showing the city, day, money and sights, as in the web game.
- **Credits** button in the menu.
- **Street furniture:** street lights, traffic lights and dumpsters break and fall over when you hit them. Hitting one near the police costs a star, and clipping a lamppost ends the Tafheet trial. Mailboxes, ATMs, utility poles, fuel pumps, palms and trees stop the car, with damage and an "Accident!" message. On foot you walk around them. The standing object is removed from the map when it is knocked down. This only works if the imported meshes allow Read/Write; if they don't, it stays standing, but you can drive through it.

**Graphics and finishing touches:**
- **Sky:** the web game's sky dome shader, with its gradient, sun glow and sun disc, horizon haze and stars at night (`Shaders/Sky.shader`).
- **Sea:** turquoise shallows fading to deep blue, two scrolling wave normal maps, sun glints and sky reflection (`Shaders/Water.shader`).
- **Post-processing:** bloom (stronger at night so lights glow), ACES tone mapping, a little extra saturation and contrast, a vignette and light film grain. It is off on the Low graphics setting.
- **Character poses:** you sit to eat and drink at the cafés. In the gym your arms lift, punch and row, and you sit on the rowing machine.
- **Shop rooms** now include the web game's furniture: the majlis sofa, damask chairs, poufs, vases and olives in the mansion and cafés, the fish counter at Shawarma Corner, and the boutique displays.
- **Souq lanterns, road-works cones and camp braziers** are placed around the map, as in the web game.
- **WebGL build settings:** Brotli compression with a decompression fallback, caching and a larger memory budget.

**Taws'eel · توصيل (phone app):** order a ride to your map pin, your homes, any city centre or any landmark. You choose Taws'eel Go (city taxi), Comfort (Emir luxury SUV) or VIP (Diwan limousine), each priced by road distance. The driver comes to the nearest road, and you press E (or tap Car) to get in. The car drives the road route to your destination, keeping to the right-hand lane and stopping for traffic. From the phone you can skip to the destination (time passes) or stop early and pay part of the fare. Drivers won't pick you up while you're wanted.

**Realism update**
- **Traffic law:** speed limits (80 km/h in town, 120 on highways, 80 on highways in a sandstorm or fog) shown on a sign next to the speedometer. Fixed speed cameras on the roads flash anything 20 km/h over the limit. Red-light cameras catch you at city junctions. Patrols ticket you for using the phone at the wheel and chase you for speeding past them, but at one star you can pull over, stop, and take a ticket instead of being arrested. Fines and black points arrive by message from Shurta · Traffic. At 24 points your licence is suspended for two days, and a patrol that sees you driving arrests you. Each clean day takes two points off.
- **Fuel:** every car has a tank sized to its type and burns fuel with distance, throttle, sand and nitro. At 15% and 5% you get a warning and a route to the nearest station. Fill up with F at the pumps (or at the garage). Run dry and you coast to a stop, then call a roadside fuel delivery.
- **Owning cars:** buy cars in the new **Sayyarati** phone app. They're delivered beside you, stay where you park them and are saved. You can insure them with Takaful (paid weekly; a write-off pays out 60%), locate them and sell them. Any other car is stolen: the owner reports it after a while and patrols that spot it come after you. A respray changes its look. If you're arrested in your own car, it's impounded until you pay $250 in Sayyarati. Cheat cars and cars from your home garage are yours.
- **Visible damage:** grey smoke from a tired engine, black smoke and flames when it's close to dying, less power below 40% health, and engine stalls below 20%. Hard crashes can burst tyres, which pull the car to one side. Wrecks burn until the fire engine comes. The garage now sells new tyres and fuel.
- **Smarter traffic:** busier roads in the morning and evening rush, quiet nights and Friday mornings, and fewer cars at prayer time in Saudi cities. People cross the road. Drivers stop for them and honk when you block them.
- **Emergency services:** ambulances, police and fire engines come to bad crashes, injured people and burning wrecks, with flashing lights, and traffic moves over for them. Paramedics get injured people back up and treat you for free if you walk up to them. Dial **999** (police), **998** (ambulance) or **997** (fire). A false call costs a $100 fine.
- **Daily life:** the five prayer times, with shops in Jeddah and Riyadh closing for about 25 minutes after each one. Shops have opening hours (boutiques 10:00 to 22:00, from 14:00 on Fridays; gym 05:00 to midnight; cafés 06:00 to 02:00; drive-throughs never close). An **energy** bar: karak and coffee give +30, sleeping fills it, and when you're exhausted you nod off at the wheel. Weekly bills cover your phone, home utilities and insurance. The HUD shows the day, the temperature, the weather and the next prayer.
- **Weather:** clear, haze, sandstorms (more often in the desert), coastal morning fog, winter rain (November to March) and the khareef mist around Salalah (June to September, using the real calendar). Weather changes the fog, light and sky, draws rain and blowing dust, cuts grip in the wet, slows traffic, and NCM sends warnings.
- **Fixed:** sleeping at home or at a camp counted the day twice.

**Car radio (GTA-style)**
- The radio now plays sound. Each station keeps playing in the background on its own clock, so when you tune in you join a song part-way through. The stereo screen shows the track you're hearing.
- Each car remembers its station. A car you get into for the first time comes tuned to a station that suits it: Karak Talk in taxis, buses, trucks and police cars, Sahara Beats in sports cars, Khaleej FM in 4x4s and Oud Classics in classics. Scooters have no radio.
- R changes station, with a short burst of tuning static. Between songs the station plays its jingle.
- Get out and the car's radio keeps playing, muffled and quieter, until you walk away. In a Taws'eel ride you hear the driver's station. The radio goes quiet in shops and is turned down in the garage and while you use the phone.
- The music is synthesised like the rest of the game's sound: Khaleeji percussion with qanun-like plucks, desert electronic, oud with riq, and two talk-show hosts. Each track name in `acts.json` gets its own generated piece.
- **Real recordings:** put audio files in `Resources/Radio/<station name>/Songs` (for example `Resources/Radio/Khaleej FM/Songs/01 Night Drive to Doha.mp3`). That station then plays them instead of the synthesised music, using the file names as titles. The optional `DJ` folder holds voice lines played over the start of a song, `Idents` holds station jingles and `Ads` holds adverts.
- Code: `Scripts/Systems/RadioPlayer.cs` and `RadioVoiceBus.cs`. WebGL can't run Unity's audio filters, so in a WebGL build only real recordings play and there's no muffling outside the car.

**Language: English or Arabic**
- The first time the game starts, it asks which language you want. You can change it later under Language in the menu.
- In Arabic, all the game's text is translated, and the letters are joined and laid out right to left. Numbers and English names keep their own order.
- The translations are in `Resources/Lang/ar.txt`, one `English<TAB>Arabic` pair per line. `#` stands for a number and `{}` for a name, so you can fix or add lines yourself. Anything without a line stays in English. Some long sentences built from several pieces are only partly translated.
- Code: `Scripts/Core/Loc.cs` and `Scripts/UI/LocText.cs`. LocText is now the text component behind every label, so new UI is translated automatically.

**Minimap, time, fuel and mileage**
- The minimap turns with you, so the road ahead is always at the top. An N on the rim shows north. The big map stays north-up.
- A game day now lasts 48 real minutes, like GTA (it was 30).
- A full tank lasts about three times longer: around 15 km for a car, and a bit less on sand or with nitro. A car left idling barely uses fuel.
- Every car has an odometer. It shows next to the speed, on the dashboard of the detailed cars and in Sayyarati. Cars on the road are second-hand, with 4,000 to 160,000 km on the clock. A new car from Sayyarati comes with only its delivery km. Driving wears a car slowly, about 1% of its condition every 10 km, but mileage alone never takes it below 30%. Every km you put on a car you own lowers its resale price, down to 40% off after 2,000 km.

**Sound of the Gulf**
- Every car you drive now has an engine sound. Before, only the loud 4x4s and V8s did. Trucks and buses rumble, scooters buzz and everyday cars hum.
- Cities have their own sound: traffic, horns down the street and people on the pavements, all quieter at night. The desert has wind, the coast has waves, and rain and sandstorms can be heard.
- At each prayer time, the adhan is heard across the city with an echo, and the car radio turns down while it plays. It is synthesised. To use a real recording instead, put it at `Resources/Sound/adhan` (and `Resources/Sound/adhan_fajr` for the dawn call if you like).
- Code: `Scripts/Systems/CitySound.cs`.

**Gulf life (B, or Gulf life in the menu)**
- **Holidays from the real calendar:**
  - Ramadan: cafés open from iftar until 03:00, shops open 10:00 to 16:00 and 20:00 to 02:00, and the iftar cannon fires at Maghrib.
  - Eid al-Fitr and Eid al-Adha: every contact sends you Eidiya, and there are fireworks over the cities at night.
  - Each country's National Day: fireworks, and car meet prizes are doubled. The dates are UAE 2 December, Saudi Arabia 23 September, Qatar 18 December, Bahrain 16 December, Kuwait 25 and 26 February, and Oman 20 November.
  - The Islamic dates are estimates and can be a day off.
- **Car meets:** Thursday and Friday nights, 21:00 to 02:00, at each city's Al-Khaleej Garage car park. Park up and your car is judged on its mods, speed, condition and plate. Prizes go up to $5,000, plus a trophy for first place.
- **VIP number plates:** new plates are offered every game week, from five digits ($800) up to a single digit ($250,000). Fit one to a car you own and it scores at car meets.
- **Trophies:** winning a drag race, street race, the camel race, the Tafheet trial, the Tal'ah dune climb, a paragliding bullseye, the Burj Al Arab helipad landing and other challenges adds a trophy. Ten trophies earn a $10,000 bonus.
- **Businesses:** a karak stand, a car rental office, a shisha café, a tyre and oil shop and a desert safari company. Each pays every morning and can be upgraded twice. Shisha and karak earn more in Ramadan, and rentals and safaris earn more at Eid.
- **Collections:** passport stamps (all six countries earn $5,000), landmarks, trophies, cars and plates.
- **One currency:** every price in every country is in dollars.
- **Borders:** crossing into another country stamps your passport.
- **Friends:** each evening one of your contacts may invite you for karak at a café in your city. On Fridays, Majid invites you to a kashta in the desert. Going earns energy, food, reputation and friendship, and every third visit they pay you back for the fuel.
- Code: `Scripts/Systems/GulfLife.cs`. Its progress is saved with your game.

## Building

- **Windows / Mac:** File > Build Profiles > Windows or macOS > Build.
- **Android:** switch to Android.
  - Set **Minimum API Level 26** or higher and **ARM64** (Player Settings > Other).
  - Build and Run.
- **iOS:** switch to iOS and build. Then open the Xcode project, set your Team and run.
- **WebGL:** switch to Web.
  - The first download is large, about 150 MB, because all models ship in Resources.
  - Moving them to Addressables later would let them download on demand.

## How it was made

The world, the landmarks and the procedurally built cars were exported directly from the running web game as glTF:

- Every 160 m map chunk was exported separately.
- Shared textures are stored once in `World/tex`.

The game data is in `Resources/Data/world.json` and uses the same coordinates as the web version. It contains:

- the tile map
- collision shapes
- shops
- landmarks
- vehicle specs
- flyover profiles

`Coords.cs` converts those coordinates to Unity space. At start-up it detects the axis mirror that the glTF importer applies, so the data and the models always line up.

The C# code was written without a Unity editor to compile it. If Unity reports a compile error, send me the message from the Console and I'll fix it.
