using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading.Tasks;

using HarmonyLib;

using Heluo;
using Heluo.Actor;
using Heluo.Animation;
using Heluo.Battle;
using Heluo.Events;
using Heluo.Utility;

using UnityEngine;

namespace QoL.Hooks
{
    //Hooks to handle Unit Skill Movement speed
    [HarmonyPatch(typeof(WuxiaUnit), "SkillMovement")]
    public class WuxiaUnit_SkillMovement_Hook
    {
        public static void Prefix(ref WuxiaCell endCell, ref float moveTime)
        {
            moveTime /= QoLMod.GetInstance().GetBattleMovementSpeed();
        }
    }

    //Hooks to handle Unit Movement speed
    [HarmonyPatch(typeof(WuxiaBattleUnit), "create_unit")]
    public class WuxiaUnit_Ctor_Hook
    {
        public static void Postfix(ref WuxiaUnit __result)
        {
            __result.MovementSpeed *= QoLMod.GetInstance().GetBattleMovementSpeed();
        }
    }


    //BattleProcessStrategy has a ProcessAnimation function that returns the time of the clip, rather than the time the animator will need.
    //We hook it and recalculate the clip time.
    [HarmonyPatch(typeof(BattleProcessStrategy), "ProcessAnimation")]
    public class BattleProcessStrategy_ProcessAnimation_Hook
    {
        public static bool Prefix(ref Task<float> __result, ref DamageInfo damageInfo, ref float attackAnimationLength)
        {
            if (damageInfo.Attacker.Actor == null)
            {
                __result = Task.FromResult(0.3f);
            }
            else
            {
                string effect = damageInfo.Skill.Item.Effect;
                AnimationClip clip = damageInfo.Attacker.Actor.PlayAnimation(effect, null, WrapMode.Once);
                float resultLength = ((clip != null) ? clip.length : 1f) / GameConfig.SkillEffectSpeed;

                if (QoLMod.GetInstance().GetSmoothBattlesEnabled())
                {
                    //We check the stacktrace and make sure we only do this if the caller is not the "Process" method from the "SummonProcessStrategy" class.
                    StackTrace stackTrace = new StackTrace();
                    bool isSummonProcess = false;
                    for (int i = 0; i < stackTrace.FrameCount; i++)
                    {
                        StackFrame frame = stackTrace.GetFrame(i);
                        MethodBase method = frame.GetMethod();
                        if (method.DeclaringType.Name != "SummonProcessStrategy")
                        {
                            isSummonProcess = true;
                            break;
                        }
                    }

                    if (!isSummonProcess)
                    {
                        resultLength *= 0.5f;
                    }
                }

                __result = Task.FromResult(resultLength);
            }

            return false;
        }
    }
}