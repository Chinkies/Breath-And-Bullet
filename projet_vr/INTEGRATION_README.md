# Export_ChasseVR_Gameplay

Contenu de la partie Gameplay VR / IA / Armes / Buggy / UI (Unity 6 - 6000.6.4f1, URP 17.6.0, XRI 3.6.1).
Tous les fichiers .meta sont inclus pour conserver les GUID et references Unity intactes.

## Dossiers inclus
- Assets/Scripts/ (scripts C# gameplay, IA, armes, buggy, UI)
- Assets/Prefabs/ (HuntingBuggy, 3 animaux, 3 armes, cartouches)
- Assets/Materials/ (materiaux prototype & textures crosshair/vignette)
- Assets/LunetteSnipe/ (RenderTexture + materiaux lunette & impact)
- Assets/Animation/ (AC_Stag.controller)
- Assets/Modeles3D/CerfModel/ (modele stag.FBX + textures)
- Assets/Modeles3D/Prefab/ (modeles fusils, buggy, winchester, ImpactMark)
- Assets/Modeles3D/projektil_FBX/ (balle)
- Assets/TurboSquid_Models/Mauser_98K_StemCell/ (Mauser 98K FBX + materiaux + textures)
- Assets/Settings/GameSettings.asset (ScriptableObject central reference par les prefabs)
- Assets/Scenes/HuntingPrototype.unity (scene de reference pour recuperer le GameplayRoot, HUD, WristMenu, StartGate, Spawner, etc.)

## Exclus volontairement
- Assets/Modeles3D/unity/ (~60 Mo de .unitypackage source et rendus non references)
- Library/, Temp/, Logs/, Samples/, VRTemplateAssets/

## Dependances externes a verifier dans le projet cible
Packages requis :
- com.unity.render-pipelines.universal (17.6.0)
- com.unity.xr.interaction.toolkit (3.6.1)
- com.unity.inputsystem (1.20.0)
- com.unity.ai.navigation (2.0.16)

Assets externes references par HuntingBuggy.prefab :
- XRI Default Input Actions.inputactions (fourni par les Starter Assets de XRI)
- Inter-Regular SDF.asset (police TMP du VR Template - remplacer par LiberationSans SDF si absente)