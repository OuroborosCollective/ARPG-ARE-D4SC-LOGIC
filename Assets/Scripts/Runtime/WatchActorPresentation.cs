using AreArpg.Core;
using UnityEngine;

namespace AreArpg.UnityClient
{
    public sealed partial class ArenaRuntime
    {
        // Sentries keep the normal enemy root/ID and animation projection. Bodies and gear are existing reviewed prefabs.
        private bool BindHumanWatch(Transform root,MonsterState monster)
        {
            var post=WorldWatchPost.Find(monster.Id);
            if(post==null || post.Family!=MonsterFamily.Human)return false;
            string body=post.Role==MonsterRole.Ranged?"RoadHunter":"EntryHero";
            if(!PassiveArtVisuals.TryBindGrounded(root,body,0f))return false;
            var rig=root.GetComponentInChildren<Animator>();
            if(rig && rig.isHuman && rig.avatar && rig.avatar.isValid)
            {
                // The soldier's avatar retargets the existing humanoid combat clips; no root motion enters the simulation.
                var donor=Resources.Load<GameObject>("ARE/Visuals/EntryEnemy1");
                var source=donor?donor.GetComponentInChildren<Animator>(true):null;
                if(source && source.avatar && source.avatar.isHuman && PassiveArtVisuals.HasPlayableClip(source.runtimeAnimatorController))
                {
                    rig.runtimeAnimatorController=source.runtimeAnimatorController;
                    rig.applyRootMotion=false;rig.Rebind();rig.Update(0f);
                }
                if(post.Role!=MonsterRole.Ranged)
                {
                    PassiveArtVisuals.DropCarried(root);
                    if(post.Role==MonsterRole.Shield && RegionalWearableRig.Find(root)?.Dress(RegionalRelic.Schlackengarde,true,false)==true)return true;
                    var hand=rig.GetBoneTransform(HumanBodyBones.RightHand);
                    if(hand)EquipmentVisual("EntryWeapon",hand,"Wachklinge");
                }
            }
            BindRoleArt(root,monster.Role);
            return true;
        }
    }
}
