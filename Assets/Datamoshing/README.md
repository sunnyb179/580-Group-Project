# Datamoshing camera trails

This prototype explores how movement speed changes the trails around foliage while navigating a forest beside a creek.

Open [DatamoshForest](../Scenes/Datamosh/DatamoshForest.unity), press **Play**, and click the Game view. Use **WASD** to move, the **mouse** to look around, and **Left Shift** to sprint. **Esc** releases the cursor. Movement accelerates and slows down smoothly; trails become stronger as the player speeds up and fade as movement stops.

A fullscreen shader uses motion vectors to shift pixels from the previous output frame and blend them into the current view. [ForestWalk](../Scripts/Datamosh/ForestWalk.cs) handles movement and mouse look. [SpeedDatamosh](../Scripts/Datamosh/SpeedDatamosh.cs) reads the player's actual horizontal speed to control both history blending and distortion. Each run starts with a fresh frame, and the history texture automatically matches the Game view resolution.

On **Player → Speed Datamosh**, **Max History Blend** controls the maximum trail persistence, **Max Warp Strength** controls distortion, and **Full Effect Speed** sets the speed at which both reach their maximum.

The original [CameraTest](../Scenes/Datamosh/CameraTest.unity) remains available as an eight-second automatic move toward a single tree.

Next steps are smooth sprint FOV expansion and recovery, tuning how trails fade during deceleration, and an effect toggle for recording comparison clips. These are planned additions.
