using System.IO;
using System.Text;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class CompetitionRouteAudit
{
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/MooMooMeadows.unity");
        var human=GameObject.FindGameObjectWithTag("Player").GetComponent<Player>();
        var output=new StringBuilder();
        var position=new Vector3(-16221.89f,23243.18f,-11898.18f);
        void Describe(string label,Transform route)
        {
            output.AppendLine(label+" nodes="+route.childCount);
            float best=float.PositiveInfinity;int nearest=0;
            for(int i=0;i<route.childCount;i++)
            {
                float d=Vector3.Distance(position,route.GetChild(i).position);
                if(d<best){best=d;nearest=i;}
            }
            for(int offset=-2;offset<=2;offset++)
            {
                int i=(nearest+offset+route.childCount)%route.childCount;
                output.AppendLine(i+" "+route.GetChild(i).position.ToString("F3"));
            }
            output.AppendLine("guide at blockage="+KartAgent.PathDirection(position,70,route,Vector3.forward).ToString("F3"));
        }
        Describe("PPO item path",human.GetComponent<ItemManager>().path);
        var paths=GameObject.Find("AI PATHS").transform;
        for(int i=0;i<paths.childCount;i++)Describe("Bot route "+i,paths.GetChild(i));
        Directory.CreateDirectory("Training/Results");
        File.WriteAllText("Training/Results/competition-route-audit.txt",output.ToString());
        Debug.Log(output.ToString());
    }
}
