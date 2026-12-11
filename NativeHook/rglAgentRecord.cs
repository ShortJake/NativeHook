using System;
using TaleWorlds.Library;

namespace NativeHook
{
    public static class rglAgentRecord
    {
        /// <summary>
        /// int;
        /// </summary>
        internal const int owner_index = 0x1c;
        internal const int jump_mult_1 = 0x180;
        internal const int jump_strength = 0x184;
        internal const int mass = 0x188;
        internal const int jump_mult_2 = 0x18c;
        internal const int disable_gravity = 0x1c8;
        internal const int external_impulse = 0x210;
        internal const int forced_lock_movement_timer = 0x220;
        internal const int freeze_horizontal_on_land = 0x225;
    }

    /// <summary>
    /// Direct view over an agent's native rglAgentRecord physics fields during AgentPhysicsStep callbacks.
    /// </summary>
    public readonly unsafe struct AgentPhysicsRecord
    {
        public IntPtr Pointer { get; }

        public AgentPhysicsRecord(IntPtr pointer)
        {
            Pointer = pointer;
        }

        public bool IsValid => Pointer != IntPtr.Zero;

        public bool DisableGravity
        {
            get => *((byte*)Pointer.ToPointer() + rglAgentRecord.disable_gravity) != 0;
            set => *((byte*)Pointer.ToPointer() + rglAgentRecord.disable_gravity) = value ? (byte)1 : (byte)0;
        }

        public float JumpMultiplier1
        {
            get => *(float*)((byte*)Pointer.ToPointer() + rglAgentRecord.jump_mult_1);
            set => *(float*)((byte*)Pointer.ToPointer() + rglAgentRecord.jump_mult_1) = value;
        }

        public int JumpStrength
        {
            get => *(int*)((byte*)Pointer.ToPointer() + rglAgentRecord.jump_strength);
            set => *(int*)((byte*)Pointer.ToPointer() + rglAgentRecord.jump_strength) = value;
        }

        public float Mass
        {
            get => *(float*)((byte*)Pointer.ToPointer() + rglAgentRecord.mass);
            set => *(float*)((byte*)Pointer.ToPointer() + rglAgentRecord.mass) = value;
        }

        public float JumpMultiplier2
        {
            get => *(float*)((byte*)Pointer.ToPointer() + rglAgentRecord.jump_mult_2);
            set => *(float*)((byte*)Pointer.ToPointer() + rglAgentRecord.jump_mult_2) = value;
        }

        public Vec3 ExternalImpulse
        {
            get => *(Vec3*)((byte*)Pointer.ToPointer() + rglAgentRecord.external_impulse);
            set => *(Vec3*)((byte*)Pointer.ToPointer() + rglAgentRecord.external_impulse) = value;
        }

        public float ForcedLockMovementTimer
        {
            get => *(float*)((byte*)Pointer.ToPointer() + rglAgentRecord.forced_lock_movement_timer);
            set => *(float*)((byte*)Pointer.ToPointer() + rglAgentRecord.forced_lock_movement_timer) = value;
        }

        public bool FreezeHorizontalOnLand
        {
            get => *((byte*)Pointer.ToPointer() + rglAgentRecord.freeze_horizontal_on_land) != 0;
            set => *((byte*)Pointer.ToPointer() + rglAgentRecord.freeze_horizontal_on_land) = value ? (byte)1 : (byte)0;
        }
    }
}
