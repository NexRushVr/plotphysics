# Changelog

Versions follow `X.Y.Z`. Test versions end in `-beta.N`.


## 0.4.0-beta.1

Test version. The stable channel stays on 0.3.1.

- New: **Fix outfit weight painting** can reduce skin poking through tight clothes when the chest or Butt bounces. Add *NexRush > PlotPhysics Fix outfit weight painting* next to *PlotPhysics*, press **Look for skin**, then choose *Copy from body* for the pieces that need it. It is off until you choose a piece. Only the uploaded copy changes.
- Limits: a few tops get a small spot at the side of the chest, sometimes without a warning, so look at your top in the game. It does not help clothes that have no room over the skin. Loose skirts are left alone. If two meshes could both be the body, the window asks which one it is. On avatars whose body is deleted under the clothes there is nothing to copy from, those pieces stay as they are.
- Butt bones named `Ass_L` and `Ass_R` are found.
- *Better weights* is now called *Smooth body weight painting*. Only the name changed.
- An avatar that does not use the new option builds the same as with 0.3.1.

## 0.3.1

- Fixed uneven left and right Butt motion with custom Softness. At 1.25, for example, the right side moved only about two thirds as far as the left. Now both sides move about the same.
- Calm, Natural, Dance and Anime with their own Softness move as before. Your saved settings stay. The fix applies on the next build.

## 0.3.0

- Install PlotPhysics through the regular VCC or ALCOM package list. The movement, saved settings and rig behavior are unchanged from 0.3.0-beta.7.
- Added four illustrated outfit examples to the English and Japanese setup instructions.

## 0.3.0-beta.7

- Butt has four Feels: Calm, Natural, Dance and Anime. Opening a scene keeps its saved settings. Its Butt motion can change on the next build, even before you apply settings again.
- Set up shows a notice in English or Japanese for the four retired Feels. Athletic maps to Calm, Natural long and Soft map to Natural, and Anime Max maps to Anime.
- Existing Natural and Anime settings can move differently without an upgrade notice. Existing Dance gains 80% Bounce on its next build without an upgrade notice.
- To enable the new chest front-back spring, open Set up and apply the settings on SDK 3.10.6 or newer. The default chest setup with one bone per side uses two hidden PhysBones, two more for touch and 25 constraints.

## 0.3.0-beta.6

- Butt can move front to back as well as up and sideways. The rig keeps its spring axes level when the pelvis tilts.
- Natural long takes longer to settle. Anime bounces higher and Anime Max goes further. Update the avatar in setup to switch it to the new rig.
- Butt uses Nothing tight. Older support choices are still read.
- **Check clothes** compares the full avatar at rest and in motion in Play mode. Watch the chest and Butt sway, hop and stop in one run.
- **Light** uses the support you choose and leaves out hand reactions, Dials and automatic outfit support.

## 0.3.0-beta.5

- Choose from Calm, Athletic, Natural, Soft, Dance and Anime. Natural is the default. Soft moves with one slow, heavy swing.
- The rig limits travel on deep shapes. Use Strength to change the amount of motion.
- **Thighs and hip sides too** uses smaller hip dips and a longer fade down the thigh.
- **Belly too** adds opt-in movement for avatars with a suitable weighted belly bone. Choose Flat, Normal or Round.

## 0.3.0-beta.4

- Set up Butt on its own or alongside the chest. Measure Size and select an initial Feel. Natural was the default. Anime moved slower and wobbled longer.
- The Butt motion table covers projections from 31 to 120 mm. Its two sides share one PhysBone with two branches.
- Butt and chest share one setup window. Each keeps its own Strength and in-game Dial.

## 0.2.0-beta.5

- **Copy share link** sends your settings to a friend. Leave out the size if you like. Open the link for a preview or paste it in Unity.
- The [web page](https://nexrushvr.github.io/plotphysics/) shows what a shared link sets, next to the normal motion, and has ready settings to try and copy.
- **共有リンクをコピー** で設定を友達に送れます。サイズは省略できます。リンクを開いてプレビューするか、Unity に貼り付けて使えます。ウェブページでは通常の揺れとの比較ができ、試してコピーできる設定例もあります。

## 0.2.0-beta.4

- **Save a finished copy** in step 4 exports a prefab that works without PlotPhysics. It uses VRChat SDK 3.10.6 or newer and saves to a new folder with notices and a dependency list. For outfit support and future fixes, install PlotPhysics from VCC or ALCOM.
- ステップ 4 の **完成コピーを保存** で PlotPhysics なしで使えるプレハブを作れます。VRChat SDK 3.10.6 以降が必要です。注意書きと依存ファイルの一覧も新しいフォルダーに保存されます。衣装への対応や今後の修正を受け取るには、VCC または ALCOM から PlotPhysics を導入してください。

## 0.2.0-beta.3

A small update for avatars whose chest has **two bones in the same place** on each side. **Did the tool say "Several bones could be the breast"? Or does your avatar have two such bones, and the tip of the chest hardly moved? Then update and upload your avatar again.** Everybody else can skip this one: with one bone per side, or with bones in a row, your chest moves as in 0.2.0-beta.2. This was tested in Unity, not in a headset.

**Fixed: two chest bones side by side**
- Some creators give each breast two bones that start in the same place and divide the skin between them. PlotPhysics stopped there and asked for the right one, but moving only one of them is never right. With a bone picked by hand, the tip moved too little or far too much. Now both move together, also when you pick one of them.
- Hands now turn the one that holds the tip.
- The old PhysBones of both bones are replaced. Before, those of the second bone stayed and pulled against the new motion.

**Fixed: two bones in the same place, one below the other**
- If the lower one holds the base of the breast instead of the tip, the whole breast now moves as one. Before, the tip could hop up to 11% too low.

**Also corrected**
- Step 1 said "One bone per side" for avatars whose second chest bone isn't named after the chest. The tool had already moved both; only the sentence was wrong.

**Good to know**
- "In the same place" means that they start less than 3 cm apart. With two bones further apart and equally plain names, the tool still stops and asks you.
- Two bones in the same place cost as many constraints as two in a row.

## 0.2.0-beta.2

This version is about hops, and about the upper half of the dial. **Did you choose no bra or a bikini in step 3? Or do you turn the dial above the middle, use a softness above 1, or use linked clothes? Then update and upload your avatar again.** Your settings stay. This comes from simulation and tests in Unity. In a headset, one person has worn an earlier build with this motion, on one avatar and at one size. The touch fix is the same as in 0.2.0-beta.1.

**Better with the dial above the middle**
- A soft chest should follow the body a moment later than a firm one. Until now it only moved more, and even a little too early. Now it comes later, as in the simulation, so it should feel softer and heavier instead of only bigger.
- In movements we had not used for tuning, the chest is now 71% off with the dial all the way up, before 80%. With softness 1.5 in step 3 it is 67% instead of 71%. With the dial at three quarters the gain is small. 0% means it moves like the simulation, 100% is no better than a chest that doesn't move.
- With the dial all the way up, the chest trembles less while you run fast.

**Better hops**
- **Big chests without a bra no longer hop far too low.** Between 860 and 1,200 mL they now reach 76 to 82% of the simulation's height with the dial in the middle, before 47 to 59%. All the way up it is 79 to 96%, before 53 to 86%. In a bikini at 985 mL it is 83% instead of 60%, and all the way up 102% instead of 97%.
- **Without a bra, the chest no longer swings in and out in step with a hop.** That was up to 117 mm and a mistake in our settings. In the simulation the chest does move sideways, but at other moments. With linked clothes it is mostly gone at 2,400 and 3,000 mL too; at other sizes a part of it is left, see below.
- **Hops, up and down:** with the dial all the way up, 99 to 102% as far as in the simulation, before 97 to 104%, on average over the nine sizes up to 985 mL. Of all 56 sizes and kinds of support, 25 got closer and 6 got worse, most of all 300 mL in a sports bra: 107% instead of 102%. With the dial in the middle, 93 to 105% as far as in the simulation, before 87 to 104%, on average over the nine sizes up to 985 mL. Of all 56 sizes and kinds of support, 6 got closer and 1 got worse, 860 mL in a sports bra: 102% instead of 100%.

**What got worse**
- **After a teleport with the dial all the way up,** the chest swings out 4 to 16 mm further than before in a third of our test cases (each size with each kind of support), most of all at 1,900 mL in a bra: 137 mm instead of 121. With linked clothes it is up to 18 mm more, at 2,400 mL in a bra: 121 instead of 102. The worst case got better, 176 mm instead of 187, and on average it is about the same. In the middle of the dial only two cases changed: 1,500 mL in a bra from 82 to 89 mm, and with linked clothes 1,900 mL in a bikini from 100 to 104.
- **Hops that were higher than the simulation are a little lower now.** At 635 mL without a bra and the dial all the way up that is 134 mm instead of 149. The simulation has 133.
- **With linked clothes,** hops without a bra at 3,000 mL are lower: 87% of the simulation's height instead of 98% in the middle of the dial, and 80% instead of 88% all the way up. At 635 mL in a bra or sports bra they are 1 to 5 points lower. Without a bra some of the swing in and out is left, 37 to 50 mm at 860 and 985 mL. It got bigger at 1,200 and 1,500 mL, by 5 to 10 mm, and at 635 mL with the dial all the way up: 25 mm instead of 4.
- **Dancing without a bra at 2,400 and 3,000 mL** moves the chest less: 75% and 64% as far as our targets in our test dance, before 84% and 70%.
- **Running with the dial all the way up,** without a bra or with one, is a little less exact in one of our tests: 91% off instead of 87%, and 66% instead of 55%. With a sports bra it got better.
- **In the middle of the dial** some sizes without a bra tremble a little more while you run fast, most at 985 mL: 4.5 mm instead of 2.8.
- **While the avatar moves at a steady 4 m/s with the dial all the way up,** the chest hangs a little further off its place in some cases. With linked clothes at 1,500 mL it is 1 to 2 mm more, for example 3.3 mm instead of 1.0 in a bra. In a bikini at 1,350 mL it is 7.0 mm; before, it changed from test to test between 5.2 and 8.6. At 3,000 mL without a bra or in a bikini it can be about 1 mm more. In a bra at 1,900 mL it is 1 mm instead of 0 at walking speed. On average over all our cases it hangs off 0.8 mm less than before.
- **Without a bra at softness 1.5,** next to nothing is gained, and 534, 635 and 985 mL are a little less exact.
- **At 3,000 mL** the chest trembled by 2 to 3 mm in two test runs.
- Not worse, but not solved: walking with the dial all the way up moves the chest only a little more than half as far as in the simulation.

**With the dial in the middle**
- **No bra from 400 mL up, or a bikini from about 740 mL up:** you will notice the better hops above. Other movements change too, because the same false swing was in them.
- **Bra or sports bra:** you will hardly notice anything. The biggest change is at 1,500 mL in a bra, where hops are about 5 mm higher.
- **Linked clothes:** all sizes have new settings. Up to 985 mL the difference is about 2 mm at most, up to 1,900 mL about 5. At 2,400 and 3,000 mL it is up to 16 and 46 mm, mostly because the false swing is gone there. On average it is a little closer to the simulation than before. A bikini at 635 mL got a little less exact.

**Fixed: a chest that sits a little off its place far out in a big world**
- Unity works with rounded numbers, and the further you are from the middle of a world, the coarser they get. With some settings our rig made that much bigger, and the chest could rest a few millimetres off its place. In 0.2.0-beta.1 it was worst at 1,900 and 2,400 mL in a bra: up to 9 mm at 300 m from the middle, and up to 28 mm at 1,000 m.
- Now it is at most 2 mm at 300 m, and mostly below 1 mm at 1,000 m, at worst 6. Up to 100 m you would not have seen it before either.

**Fixed: old chest PhysBones that stayed on the avatar**
- Avatars with several small chest bones per side could keep the PhysBones on them when *PlotPhysics better weights* had moved the skin to the main bones. They moved nothing, but they counted for the rank and for the Android and iOS limit. Now they go. Ribbons and jewellery keep theirs.

**Good to know**
- With the dial it needs two more constraints, now 22 with two breast bones per side. The number of PhysBones, the synced bits and your avatar's performance rank stay the same.
- It needs VRChat SDK 3.10.6 or newer. On an older one the chest moves as in 0.2.0-beta.1.

## 0.2.0-beta.1

This is 0.1.0-beta.3 plus skin weights: how far the skin follows the chest bones. Your settings stay. The motion stays the same too, except on bodies that are cut away under the clothes. Touch reaches less far on many avatars, see below.

- **Weight check.** Step 1 says in one or two sentences whether your avatar's weights suit realistic motion, and why. It only looks.
- **Better weights, optional.** If the check finds a problem, the new component *PlotPhysics better weights* makes smoother chest weights on the uploaded copy. Off until you move its slider. Your own meshes stay as they are, and 0 brings everything back. Clothes on the chest change along, so they stay in step with the body. Armour that hangs on the chest bone alone is left as it is.
- **If your weights are fine, it says so and tells you to leave them.** Of 24 bodies, 17 were fine.
- **Avatars without chest bones** can get one bone per side, on the uploaded copy only.
- **Brush** in the Scene view to add, remove or smooth by hand, on both sides at once, with undo.
- **Blender add-on,** a separate download, tested in Blender 4.5, 5.0 and 5.3, with the same check, the same weights, painting, and a button that puts the old weights back.
- English and Japanese. So far one person has worn new weights in a headset, on one avatar.

**Fixed: hands and arms moved the chest from too far away**
- Many avatar makers draw a curve over the touch radius of their chest PhysBones. We took over the radius without the curve. On such an avatar a hand 25 cm away could already push the chest, and so could an arm or elbow, because touch also comes from colliders that the maker put on arms, elbows or the other breast. The chest could then point up, swerve, or rest in a slightly wrong place. All earlier versions do that.
- Now the curve counts too, so touch reaches about as far as with the maker's own PhysBones. From the front it can react a few centimetres earlier than theirs, because ours goes right up to the skin. **Did your chest move when nothing touched it? Then please update and upload again.**

**Fixed: false warnings about rank and constraints**
- Step 4 could say that your Quest rank drops to Medium when it doesn't, and an Android or iOS upload could stop with a wrong "Constraint depth" message. The numbers are now the ones that the VRChat SDK window shows.

**Fixed: bodies cut away under the clothes**
- This is about avatars with two chest bones per side whose chest skin was deleted under the clothes, for example in Blender. The tool read the split between the two bones from the edge that was left. The chest could then move as one block, and touch could sit in the wrong place. All earlier versions do that.
- Now it reads the skin that an outfit brings along. If there is none, it uses a safe guess and tells you in step 4.
- **Is your avatar like that?** Then please update and upload it again. Bodies that are only hidden or shrunk under the clothes were always read correctly.

**Corrected numbers for hops**
- Our earlier notes said that hops reach 86% of the simulation or more. That counted movement in every direction, also a sideways swing that shouldn't be there. Up and down alone, a chest without a bra reaches only 47 to 59% between 860 and 1,200 mL. The motion itself is the same as in 0.1.0-beta.3. A better one for these sizes is in the works. See the known limits in the README.

## 0.1.0-beta.3

A corrected version for sizes above 985 mL. **Is your size above 985 mL? Then please update and upload your avatar again.** Do the same if you set 985 mL and linked clothes. For everyone else the motion is the same as before. Settings stay, and you don't need to measure again.

**Fixed: big chests hung off to the side**
- In 0.1.0-beta.2, a chest above 985 mL did not come back to its place while the avatar moved at a steady speed. At a jog it hung off by about 4 cm at 1,350 mL and 11 cm at 3,000 mL without a bra. That was our mistake.
- The settings for these sizes are new. At the same speed the chest now stays within about 5 mm of its place.
- Lively dances no longer move about twice as much as they should there. In our test dance a loose top now reaches 70 to 114% of the target and more support 88 to 123%. Hops reach 86 to 100%.
- The price: after a teleport, a big chest in a loose top swings out further than before. After a jump of 5 m it can be up to 140 mm in the worst direction.
- A new test moves avatars at three steady speeds before every release and stops it if a chest hangs off again.

**Fixed: smaller things**
- After you measured again or changed something, step 4 could say "ready to upload" although your avatar still had the old values. Now the window says "Not on your avatar yet", with the button **Update my avatar** next to it.
- **Test the upload** no longer stops a PC project because of the limits of Android and iOS. It shows a note, as a real upload for PC does.
- After updating from 0.1.0-beta.1 in VCC or ALCOM, or after switching between the `.unitypackage` and VCC or ALCOM, the first upload can stand still at "Compiling Scripts". The window now warns you before it happens and says what to do: close Unity, delete the folder `Library/Bee` and open the project again.

## 0.1.0-beta.2

Your settings stay. To get the new motion, upload your avatar again.

**Better motion**
- Bounces are bigger: a hop now reaches 86 to 101% of the simulation's movement, before it was 59 to 81%.
- The price: some dances now move about 15 to 30% more than the simulation. If it is too much, turn the dial down.
- Sizes up to 3,000 mL. Above 985 mL the window says how sure a size is, down to "a guess".
- New choice "Max support" for very tight compression, an estimate.

**Better size**
- **Measure my avatar** counts what body sliders add in full. Big chests read up to a third too small before, so if yours is big, measure again, press **Update my avatar** in step 4 and save the scene.
- No more false alarm about the height for avatars in heels, and an outfit is no longer taken for the skin.
- The outline goes up to 3,000 mL and holds what its number says.

**Safer**
- Bones on the head, such as ears, are never suggested, and picking them by hand stops with a message.
- The upload stops when another breast physics add-on moves the same chest.
- Before an avatar goes above VRChat's limits for Android and iOS, the tool asks. Uploads for Android and iOS stop then.
- Works with VRChat SDK 3.9.0 and newer, so adding it leaves the SDK of most projects alone. Below 3.10.6, arm swing is left out.

**Easier**
- **Preview** turns the Scene view to the chest, and says when the avatar is hidden.
- **Paste recipe** lists every value it changes and keeps a size you measured or set.
- Swimsuits are guessed as bra, compression tops, binders and shapewear as sports bra.
- VCC and ALCOM can take over from a copy in `Assets/PlotPhysics`. Two copies in one project no longer break the VRChat SDK.
- One sentence instead of errors when the VRChat SDK is missing. Fewer wrong notes, and no English left in the Japanese window.
- Web page: a change shows at once, also while paused or with animations turned off.

## 0.1.0-beta.1

First public test version, under the MIT License.

- Moves the chest of an adult avatar with settings fitted to the NatuPy simulation: 9 sizes, 4 supports, softness 1 to 2.
- Finds the chest bones by name and position, for three common setups. You can also pick them by hand.
- In-game dial (8 synced bits). Optional second dial for softness.
- Touch by hands, optional pull of swinging arms.
- Clothes that change the support while they are worn, without synced bits.
- A step-by-step window in English and Japanese, and the same steps as commands for agents and scripts.
- Finds the size: measured from the avatar's mesh, matched by eye with an outline, or typed.
- Pastes a recipe from the web page.
- Changes nothing in your scene. The parts exist only on the copy that is uploaded, or while you press Play.
