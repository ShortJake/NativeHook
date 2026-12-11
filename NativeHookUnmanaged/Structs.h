#pragma once
struct MethodCallbackAddressStruct
{
    LPCVOID OnPostAiTick;
    LPCVOID OnPostAgentTick;
    LPCVOID AfterUpdateDynamicsFlags;
    LPCVOID OnAnimTreeTick;
    LPCVOID AnimGetEntitialQuat;
    LPCVOID AnimSysGetBlendedAnimStruct;
    LPCVOID OnPreAiTick;
    LPCVOID OnPreAgentTick;
    LPCVOID OnAiChangedIntent;
    LPCVOID OnPreAgentPhysicsStep;
    LPCVOID OnPostAgentPhysicsStep;
};

enum NativeHookConfiguration : unsigned long
{
    Config_AiTick = 1,
    Config_AgentTick = 2,
    Config_UpdateDynamicsFlags = 4,
    Config_AnimTreeTick = 8,
    Config_AnimGetEntitialQuat = 16,
    Config_AnimSysGetBlendedAnimStruct = 32,
    Config_AgentPhysicsStep = 64,
};