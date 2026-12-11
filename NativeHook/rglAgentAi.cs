using System;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace NativeHook
{
    /// <summary>
    /// Native rglAgent_ai offsets (agent + 0x888) verified against TaleWorlds.Native.dll v1.5.7.
    /// </summary>
    public static class rglAgentAi
    {
        internal const int state = 0x14f8;
        internal const int target_agent_index = 0x1504;
        internal const int cached_movement_flags = 0x1600;
        internal const int cached_event_flags = 0x1604;
        internal const int defend_dir = 0x2248;
        internal const int attack_dir = 0x224c;
        internal const int wield_slot = 0x2250;

        public unsafe static UIntPtr GetAiPointer(this Agent agent)
        {
            if (agent == null) throw new ArgumentNullException(nameof(agent));
            UIntPtr agentPtr = agent.GetPointer();
            if (agentPtr == UIntPtr.Zero) return UIntPtr.Zero;
            ulong aiPtr = *(ulong*)(agentPtr + rglAgent.agent_ai).ToPointer();
            return new UIntPtr(aiPtr);
        }

        public unsafe static int GetAiState(this Agent agent)
        {
            var ai = agent.GetAiPointer();
            return ai == UIntPtr.Zero ? -1 : *(int*)(ai + state).ToPointer();
        }

        public unsafe static int GetAiTargetAgentIndex(this Agent agent)
        {
            var ai = agent.GetAiPointer();
            return ai == UIntPtr.Zero ? -1 : *(int*)(ai + target_agent_index).ToPointer();
        }

        public unsafe static void SetAiTargetAgentIndex(this Agent agent, int targetAgentIndex)
        {
            var ai = agent.GetAiPointer();
            if (ai != UIntPtr.Zero)
                *(int*)(ai + target_agent_index).ToPointer() = targetAgentIndex;
        }

        /// <summary>
        /// Native AI attack direction (-2 = none, -1 = clear/auto, 0 = Up, 1 = Down, 2 = Left, 3 = Right).
        /// </summary>
        public unsafe static int GetAiAttackDirection(this Agent agent)
        {
            var ai = agent.GetAiPointer();
            return ai == UIntPtr.Zero ? -2 : *(int*)(ai + attack_dir).ToPointer();
        }

        public unsafe static void SetAiAttackDirection(this Agent agent, int direction)
        {
            var ai = agent.GetAiPointer();
            if (ai != UIntPtr.Zero)
                *(int*)(ai + attack_dir).ToPointer() = direction;
        }

        /// <summary>
        /// Native AI defend/block direction (-2 = none, -1 = clear/auto, 0 = Up, 1 = Down, 2 = Left, 3 = Right).
        /// </summary>
        public unsafe static int GetAiDefendDirection(this Agent agent)
        {
            var ai = agent.GetAiPointer();
            return ai == UIntPtr.Zero ? -2 : *(int*)(ai + defend_dir).ToPointer();
        }

        public unsafe static void SetAiDefendDirection(this Agent agent, int direction)
        {
            var ai = agent.GetAiPointer();
            if (ai != UIntPtr.Zero)
                *(int*)(ai + defend_dir).ToPointer() = direction;
        }

        public unsafe static int GetAiWieldSlot(this Agent agent)
        {
            var ai = agent.GetAiPointer();
            return ai == UIntPtr.Zero ? -1 : *(int*)(ai + wield_slot).ToPointer();
        }

        public unsafe static void SetAiWieldSlot(this Agent agent, int slotIndex)
        {
            var ai = agent.GetAiPointer();
            if (ai != UIntPtr.Zero)
                *(int*)(ai + wield_slot).ToPointer() = slotIndex;
        }
    }
}
