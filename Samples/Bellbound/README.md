# Bellbound

Deliver the last parcel across three mountain passes. Reach each bell to open the next trail. Coins and star crates are optional. Each pass starts with three hearts and an empty pouch.

Open this folder in Workshop and select **Play Project**, or create a fresh copy with **File → New Project → Bellbound**. Use **Play Scene** to practice one pass. You can also open `MyGame.csproj` in Visual Studio and press F5.

| Input | Action |
| --- | --- |
| W / S or Up / Down, Enter | Pick a trail and start. You can also click a trail or press 1, 2 or 3. |
| A / D or Left / Right | Run |
| Space or Up | Jump. Release early for a short hop. Hold through a stomp for a high bounce. |
| R | Restart the current pass |
| M | Return to the map |
| Esc | Quit |

Jump through the thin platforms from below. Land on beetles to clear them. Hit a star crate from underneath for a bonus coin. Touching a beetle from the side or falling into a gap costs one heart and returns you to the trailhead. Coins and cleared enemies stay cleared until you press R.

## Edit a route

- Select **Courier → Properties** in the script panel to adjust run and jump speeds. The camera follows horizontally and stops at the scene edges. The framing and HUD use a 960 × 540 design.
- Copy a patrol, coin or ledge in the Hierarchy. Keep its groups, script and physics components. Adjust patrol speed and radius in **Properties** so the beetle stays over solid ground.
- Select **Summit bell → Properties** to change the destination. Select a route on the map to configure its scene button.
- The pose, coin, beetle, digit and heart frames use file names in `Scripts/`. Preserve those names when replacing the artwork, or change the matching script. The on-screen key hints show the default bindings.

## Replay

In Visual Studio, open `2D-Engine.sln` and run `BellboundCompletesAllThreePasses` in Test Explorer. To check a separate copy, run `dotnet run -c Release -- --verify-gameplay` from its game folder.

The replay checks the supplied layouts with simulated inputs, including menu navigation, losing all hearts, retrying, animation, pickups, stomps, camera travel and all three exits. Update the takeoff positions in `GameplayCheck.cs` if you redesign the routes.

All PNG artwork was drawn specifically for this sample.
