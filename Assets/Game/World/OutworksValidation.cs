#if UNITY_EDITOR
using System;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Fusion;
using UnityEngine;
using UnityEngine.AI;

namespace HeroesOfDragonland.Multiplayer
{
    public static class OutworksValidation
    {
        private static void Check(bool ok,string requirement)
        {
            if (!ok) throw new InvalidOperationException("[M128] FAIL " + requirement);
            Debug.Log("[M128] PASS " + requirement);
        }

        private static async Task Wait(Func<bool> ready)
        {
            for(int i=0;i<200;i++)
            {
                if (!Application.isPlaying) throw new OperationCanceledException();
                if (ready()) return;
                await Task.Delay(100);
            }
            throw new TimeoutException("[M128] Timed out waiting for the local match.");
        }

        public static void CheckLayout()
        {
            var pieces = UnityEngine.Object.FindObjectsByType<BreakableCover>().OrderBy(p=>p.Slot).ToArray();
            Check(pieces.Length==NetworkMatch.CoverCapacity && pieces.Select((p,i)=>p.Slot==i).All(x=>x),"unique network slots");
            int half = pieces.Length / 2;
            for(int i=0;i<half;i++)
            {
                var a=pieces[i]; var b=pieces[i+half];
                if ((a.transform.position+b.transform.position).sqrMagnitude>.0001f || a.Durability!=b.Durability ||
                    Vector3.Dot(a.transform.forward,b.transform.forward)>-.999f)
                    throw new InvalidOperationException("Asymmetric cover: "+a.name);
            }
            Check(pieces.All(p=>p.IsAlive && p.GetComponent<BoxCollider>().enabled && p.GetComponent<NavMeshObstacle>().carving),
                "mirrored, solid cover with navigation carving");
            foreach(var box in pieces[0].transform.parent.GetComponentsInChildren<BoxCollider>())
                foreach(var other in Physics.OverlapBox(box.transform.TransformPoint(box.center),box.size*.485f,
                    box.transform.rotation,~0,QueryTriggerInteraction.Ignore))
                    if(other!=box && other.name!="Ground" && !other.GetComponentInParent<NetworkObject>())
                        throw new InvalidOperationException("Overlapping scenery: "+box.name+" and "+other.name);
            Debug.Log("[M128] PASS no static overlap");
        }

        // Explicit editor fixture for a running local Single session in the lobby.
        public static async void Run()
        {
            var b=UnityEngine.Object.FindAnyObjectByType<MultiplayerBootstrap>();
            var m=b.GetComponent<NetworkFortressSpawner>().Match;
            if (!b.Running || b.Runner.GameMode!=GameMode.Single || m==null || m.State!=MatchPhase.Lobby)
                throw new InvalidOperationException("Start a local match with five bots first.");
            try
            {
                CheckLayout();
                var target=UnityEngine.Object.FindObjectsByType<BreakableCover>().First(c=>c.Slot==0);
                var mesh=target.GetComponent<MeshFilter>();
                var intact=mesh.sharedMesh;
                Check(target.TakeDamage(999,b.gameObject)==0,"lobby rejects damage");
                m.RPC_SetReady(true);
                await Wait(()=>m.CanStartLobby);
                Check(m.TryStartLobby(),"start 3v3");
                await Wait(()=>m.CanPlay);
                var player=b.Runner.GetPlayerObject(b.Runner.LocalPlayer);
                Check(target.TakeDamage(999,player.gameObject)==0,"reject damage outside combat resolution");
                Vector3 aim=target.transform.forward;
                var origin=target.transform.position-aim*1.46f;
                player.GetComponent<NetworkTransform>().Teleport(origin+Vector3.up*1.05f,Quaternion.LookRotation(aim));
                b.TestFacing=new Vector2(aim.x,aim.z);
                b.TestInput=Vector2.zero;
                b.TestAttack=false;
                await Task.Delay(500);
                bool damaged=false;
                for(int i=0;i<16 && target.IsAlive;i++)
                {
                    if (!Application.isPlaying) return;
                    b.TestAttack=true;
                    await Task.Delay(210);
                    b.TestAttack=false;
                    await Task.Delay(750);
                    Debug.Log($"[M128] swing {i+1}, durability {target.Remaining}, distance {Vector3.Distance(player.transform.position,origin)}");
                    damaged |= target.IsAlive && mesh.sharedMesh!=intact;
                }
                Check(damaged,"partial damage mesh");
                Check(!target.IsAlive && !target.GetComponent<BoxCollider>().enabled && !target.GetComponent<NavMeshObstacle>().enabled,
                    "melee destroys cover and opens the route");
                Check(!Physics.Raycast(origin+Vector3.up,aim,out _,2.35f,~0,QueryTriggerInteraction.Ignore),"breach clears line of fire");
                await Task.Delay(1800);
                typeof(NetworkMatch).GetMethod("BeginReturn",BindingFlags.NonPublic|BindingFlags.Instance)
                    .Invoke(m,new object[]{TelemetryEndReason.SessionClosed});
                await Wait(()=>m.State==MatchPhase.Lobby);
                m.RPC_SetReady(true);
                await Wait(()=>m.CanStartLobby);
                Check(m.TryStartLobby() && target.Remaining==target.Durability && mesh.sharedMesh==intact &&
                    target.GetComponent<BoxCollider>().enabled && target.GetComponent<NavMeshObstacle>().enabled,"reset on rematch");
                Debug.Log("[M128] PASS ALL");
            }
            catch(Exception e) { Debug.LogException(e); }
            finally
            {
                if (b!=null) { b.TestFacing=null; b.TestInput=null; b.TestAttack=null; }
            }
        }
    }
}
#endif
