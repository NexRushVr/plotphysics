# PlotPhysics weights for Blender

A free add-on that checks, smooths and paints the chest weights of an adult avatar. Tested in Blender 4.5, 5.0 and 5.3. It should run from 4.2 on. · [日本語](BLENDER.ja.md) · [Back to the start](README.md)

**Install:** download `plotphysics_weights-0.2.0.zip` from the [releases](https://github.com/NexRushVr/plotphysics/releases), drag it into the Blender window and confirm. It has no part in VCC or ALCOM. Press N in the 3D view and open the tab **PlotPhysics**.

1. **Check.** Click on the body (or on the magnifier, which looks for it), then *Check the weights*. This changes nothing.
   - *Your weights are fine. Leave them as they are.* You are done.
   - *Your weights could be better.* It says why and how much new weights would bring. Go on with 2.
   - *The chest cannot move yet.* The body has no chest bones (tick *Add breast bones* in step 2), or no skin follows them (step 2 makes the weights).
2. **Make better weights.** Tick that the character is an adult, choose what is worn (Bikini fits best if that changes), press the button. Clothes on the chest change along if they are visible. Show the outfits you want to change, hide what should stay as it is.
3. **Paint by hand**, if you like. Only the body is shown, the right bone is picked, both sides are painted at once. *Done painting* brings the rest back.
4. **Go back.** *Put the old weights back* restores everything around the chest, on the body and the clothes, even after saving and opening the file again. Ctrl+Z works too.

Then export the FBX as you always do. Bones, shape keys and points keep their order.

**Good to know**
- Work on a copy of your file, as with every tool that changes a mesh.
- **Body cut away under the clothes?** Then there is nothing to check, and the add-on says so. Do it on the version of your file where the body is still whole.
- "Fine" means close to the simulation. Whether you like the look is up to you.
- If points were added or deleted since, the old weights no longer fit. The add-on then says so and leaves that mesh alone.
- **Clothes stay in step with the new body weights, no more.** Clothes that never fitted stay that way.
- A piece that hangs on the chest bone alone is taken for armour and left as it is, also a normal top that is weighted like that. The message names it. To change it anyway, give it some weight on the chest bones first, for example with *Data Transfer* from the body.
- To leave one garment alone, hide it before step 2.
- Already using the weights option in the Unity tool? Use one of the two, not both.
