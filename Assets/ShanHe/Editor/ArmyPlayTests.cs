using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using ShanHe.ThreeD;

// Batch entry point for a disposable RiverPass Play session.
[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
public static class ArmyPlayTests
{
    const string Key="ShanHe.Phase2.Play";
    const string Scene="Assets/ShanHe/Scenes/RiverPass.unity";
    static int phase, earliest, measuredFrame;
    static double measuredAt;
    static string FrontFile => Path.Combine(Application.dataPath,"../Library/Front.txt");
    static string CombatFile => Path.Combine(Application.dataPath,"../Library/Combat.txt");
    static string FormationFile => Path.Combine(Application.dataPath,"../Library/Formation.txt");
    static string Output => Path.Combine(Application.dataPath,"../Library/ArmyPlay.txt");
    public static void Run()
    {
        if(!Application.isBatchMode)throw new InvalidOperationException("Use batch mode");
        phase=earliest=0;
        EditorSceneManager.OpenScene(Scene);
        File.WriteAllText(Output,"");
        double start=EditorApplication.timeSinceStartup;
        void Enter()
        {
            if(EditorApplication.timeSinceStartup-start<10)return;
            EditorApplication.update-=Enter;
            SessionState.SetBool(Key,true);
            EditorApplication.EnterPlaymode();
        }
        EditorApplication.update+=Enter;
    }
    [InitializeOnLoadMethod]
    static void Listen()=>EditorApplication.update+=Step;
    static void Step()
    {
        if(!Application.isBatchMode||!SessionState.GetBool(Key,false)||!EditorApplication.isPlaying||
            Time.frameCount<Math.Max(12,earliest))return;
        try
        {
            var map=UnityEngine.Object.FindAnyObjectByType<MapInteraction>();
            if(phase==6)
            {
                if(!map.Armies.FrontReloaded())throw new Exception("Front reload");
                File.AppendAllText(FrontFile,"PASS reload claims and buildings\n");
                SessionState.SetBool(Key,false);
                EditorApplication.Exit(0);
                return;
            }
            if(phase==5)
            {
                if(!map.Armies.CombatReloaded())throw new Exception("Combat reload");
                File.AppendAllText(CombatFile,"PASS reload ten engagements\n");
                File.WriteAllText(FrontFile,"");
                map.Armies.FrontChecks(line=>File.AppendAllText(FrontFile,line+"\n"));
                phase=6;
                earliest=Time.frameCount+12;
                EditorSceneManager.LoadSceneInPlayMode(Scene,new UnityEngine.SceneManagement.LoadSceneParameters(
                    UnityEngine.SceneManagement.LoadSceneMode.Single));
                return;
            }
            if(phase==4)
            {
                int frames=Time.frameCount-measuredFrame;
                double seconds=Time.realtimeSinceStartupAsDouble-measuredAt;
                if(frames<120||map.Armies.Combat.Ticks<4)return;
                File.AppendAllText(CombatFile,$"FPS {frames/seconds:F2} frames {frames} seconds {seconds:F3} "+map.Armies.CombatProfile()+"\n");
                phase=5;
                earliest=Time.frameCount+12;
                EditorSceneManager.LoadSceneInPlayMode(Scene,new UnityEngine.SceneManagement.LoadSceneParameters(
                    UnityEngine.SceneManagement.LoadSceneMode.Single));
                return;
            }
            if(phase==3)
            {
                int frames=Time.frameCount-measuredFrame;
                if(frames<60)return;
                double seconds=Time.realtimeSinceStartupAsDouble-measuredAt;
                File.AppendAllText(FormationFile,$"FPS frames {frames} seconds {seconds:F3} fps {frames/seconds:F2} "+map.Armies.ProfileReport()+"\n");
                File.WriteAllText(CombatFile,"");
                map.Armies.CheckCombat(line=>File.AppendAllText(CombatFile,line+"\n"));
                phase=4;
                measuredFrame=Time.frameCount;
                measuredAt=Time.realtimeSinceStartupAsDouble;
                return;
            }
            if(phase==0)
            {
                PlacementTests.Run();
                File.WriteAllText(Path.Combine(Application.dataPath,"../Library/PlacementPlay.txt"),PlacementTests.Report);
                // PlacementTests leaves four live producers in its disposable match.
                BuildingPlacement.ResetPlacementFixture();
            }
            else map.Armies.CheckScene(line=>File.AppendAllText(Output,line+"\n"),phase==2);
            if(phase++==2)
            {
                string file=Path.Combine(Application.dataPath,"../Library/Movement.txt");
                File.WriteAllText(file,"");
                map.Armies.TestMovement(line=>File.AppendAllText(file,line+"\n"));
            }
            if(phase==3)
            {
                File.WriteAllText(FormationFile,"");
                map.Armies.CheckFormations(line=>File.AppendAllText(FormationFile,line+"\n"));
                measuredFrame=Time.frameCount;
                measuredAt=Time.realtimeSinceStartupAsDouble;
                return;
            }
            earliest=Time.frameCount+15;
            EditorSceneManager.LoadSceneInPlayMode(Scene,new UnityEngine.SceneManagement.LoadSceneParameters(
                UnityEngine.SceneManagement.LoadSceneMode.Single));
        }
        catch(Exception ex)
        {
            SessionState.SetBool(Key,false);
            Debug.LogException(ex);
            File.AppendAllText(Output,ex.ToString());
            EditorApplication.Exit(1);
        }
    }
}
