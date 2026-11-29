using System;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.Animations;
using Object = UnityEngine.Object;

public static class RaceRosterBuilder
{
    static T Load<T>(string path) where T : Object
    {
        var asset = AssetDatabase.LoadAssetAtPath<T>(path);
        if (!asset) throw new Exception("Missing roster asset: " + path);
        return asset;
    }
    public static void Validate()
    {
        var roster = Load<RaceRoster>("Assets/Resources/RaceRoster.asset");
        if (roster.drivers.Length != 7 || roster.gridSlots.Length != 7
            || roster.drivers.Select(d => d.driverName).Distinct().Count() != 7
            || roster.drivers.Select(d => d.model).Distinct().Count() != 7
            || roster.drivers.Select(d => d.resultIconIndex).OrderBy(i => i).SequenceEqual(Enumerable.Range(1, 7)) == false)
            throw new Exception("Invalid seven-character roster");
        foreach (var driver in roster.drivers)
            if (!driver.model || !driver.animations || !driver.suit || !driver.face || !driver.mapIcon || driver.size <= 0)
                throw new Exception("Incomplete appearance: " + driver.driverName);
        Debug.Log("ROSTER ASSETS passed=True");
    }
    public static void Build()
    {
        try
        {
            string[] names = { "Toad", "Shyguy", "Waluigi", "Lemmy", "Baby Mario", "Peach" };
            string[] labels = { "Toad", "Maskass", "Waluigi", "Lemmy", "Bébé Mario", "Peach" };
            string root = "Assets/Models/CharacterTexturesAndAnim/";
            string[] bodies = { "Wii U - Mario Kart 8 - Toad/Toad/ToadBody.mat", "Shy Guy Stuff/Shyguy.mat", "WaluigiTex/Texture/Body Waluigi.mat", "Wii U - Mario Kart 8 - Lemmy/Tex/Lemmy Body.mat", "Wii U - Mario Kart 8 - Baby Mario/Tex/BabyMarioBody.mat", "Wii U - Mario Kart 8 - Peach/TEx/PeachBody.mat" };
            string[] faces = { "Wii U - Mario Kart 8 - Toad/Toad/faceNormalToad.mat", "Shy Guy Stuff/Shyguy 1.mat", "WaluigiTex/Texture/Waluigi Face 1.mat", "Wii U - Mario Kart 8 - Lemmy/Tex/Lemmy Face.mat", "Wii U - Mario Kart 8 - Baby Mario/Tex/Baby Mario Face.mat", "Wii U - Mario Kart 8 - Peach/TEx/PEachFace.mat" };
            string[] icons = { "Toad", "shyguyMap", "Waluigi Map", "LemmyMap", "Baby Mario Map", "PeachMap" };
            if (!AssetDatabase.IsValidFolder("Assets/ANimations/RaceDrivers")) AssetDatabase.CreateFolder("Assets/ANimations", "RaceDrivers");
            var luigi = Load<DuelDriverAppearance>("Assets/Resources/DuelLuigi.asset");
            var profiles = new DuelDriverAppearance[7]; profiles[0] = luigi;
            for (int i = 0; i < names.Length; i++)
            {
                string path = "Assets/Models/Characters/" + names[i] + ".fbx";
                var importer = (ModelImporter)AssetImporter.GetAtPath(path);
                importer.animationType = ModelImporterAnimationType.Generic;
                importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                var clips = importer.defaultClipAnimations;
                foreach (var clip in clips) clip.loopTime = clip.name == "Idle";
                importer.clipAnimations = clips;
                importer.SaveAndReimport();
                var idle = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().Single(c => c.name == "Idle");
                if (AnimationUtility.GetCurveBindings(idle).Length == 0) throw new Exception("Empty idle animation: " + names[i]);
                string controllerPath = "Assets/ANimations/RaceDrivers/" + names[i] + ".controller";
                var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);
                if (!controller)
                {
                    controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
                    controller.AddMotion(idle);
                }
                string assetPath = "Assets/Resources/Rival" + names[i].Replace(" ", "") + ".asset";
                var profile = AssetDatabase.LoadAssetAtPath<DuelDriverAppearance>(assetPath);
                if (!profile)
                {
                    profile = ScriptableObject.CreateInstance<DuelDriverAppearance>();
                    profile.size = names[i] == "Peach" ? .96f : .74f;
                    AssetDatabase.CreateAsset(profile, assetPath);
                }
                profile.driverName = labels[i]; profile.resultIconIndex = i + 2;
                profile.model = Load<GameObject>(path); profile.animations = controller;
                profile.suit = Load<Material>(root + bodies[i]); profile.face = Load<Material>(root + faces[i]);
                profile.mapIcon = Load<Sprite>("Assets/Sprites/Maps/MapPlayer/" + icons[i] + ".png");
                // Preserve the seat fit checked in the live scene; imported animation bounds
                // are not a reliable basis for sizing these legacy skinned models.
                EditorUtility.SetDirty(profile); profiles[i + 1] = profile;
                Debug.Log("ROSTER PROFILE " + labels[i] + " size=" + profile.size + " offset=" + profile.seatOffset);
            }
            var roster = AssetDatabase.LoadAssetAtPath<RaceRoster>("Assets/Resources/RaceRoster.asset");
            if (!roster) { roster = ScriptableObject.CreateInstance<RaceRoster>(); AssetDatabase.CreateAsset(roster, "Assets/Resources/RaceRoster.asset"); }
            roster.drivers = profiles;
            roster.gridSlots = new[] {
                new Vector3(-53.77612f,14.83276f,5.81371f), new Vector3(-54.48706f,14.83407f,4.79771f),
                new Vector3(-55.90974f,14.83407f,2.76571f), new Vector3(-56.62064f,14.83276f,1.74971f),
                new Vector3(-57.33186f,14.83407f,.73371f), new Vector3(-54.13146f,14.83407f,-.28229f),
                new Vector3(-54.84265f,14.83407f,-1.29829f) };
            EditorUtility.SetDirty(roster); AssetDatabase.SaveAssets();
            EditorApplication.Exit(0);
        }
        catch (Exception error) { Debug.LogException(error); EditorApplication.Exit(1); }
    }
}
