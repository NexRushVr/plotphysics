# Changelog

Versions follow `X.Y.Z`. Test versions end in `-beta.N`.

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
