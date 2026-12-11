#include "pch.h"
#include "AgentPhysicsStepHook.h"
using namespace std;

LPCVOID AgentPhysicsStepHook::Address = 0;
const string AgentPhysicsStepHook::Name = "AgentPhysicsStep";
const NativeHookConfiguration AgentPhysicsStepHook::ConfigValue = Config_AgentPhysicsStep;
const string AgentPhysicsStepHook::Signature = "48 8b c4 48 89 58 08 48 89 70 10 48 89 78 18 41 56 48 81 ec 90 00 00 00 f3 0f 10 89 68 01 00 00";
bool(*AgentPhysicsStepHook::PreManagedCallback)(int agentIndex, float dt, LPVOID dynamicsSystemPtr, LPVOID agentRecordPtr) = 0;
void(*AgentPhysicsStepHook::PostManagedCallback)(int agentIndex, float dt, LPVOID dynamicsSystemPtr, LPVOID agentRecordPtr) = 0;
void(*AgentPhysicsStepHook::Original)(LPBYTE, LPVOID, float, LPBYTE) = 0;

void AgentPhysicsStepHook::Detour(LPBYTE dynamicsSystemPtr, LPVOID missionPtr, float dt, LPBYTE agentRecPtr)
{
	int agentIndex = *(int*)(dynamicsSystemPtr + 0x04);
	if (agentIndex < 0 && agentRecPtr != 0)
	{
		agentIndex = *(int*)(agentRecPtr + RGL_AGENT_RECORD_owner_index);
	}
	bool runOriginal = true;
	if (PreManagedCallback != 0)
	{
		runOriginal = PreManagedCallback(agentIndex, dt, dynamicsSystemPtr, agentRecPtr);
	}
	if (runOriginal)
	{
		Original(dynamicsSystemPtr, missionPtr, dt, agentRecPtr);
	}
	if (PostManagedCallback != 0)
	{
		PostManagedCallback(agentIndex, dt, dynamicsSystemPtr, agentRecPtr);
	}
}

void AgentPhysicsStepHook::Create(NativeHookConfiguration currentConfig, LPCVOID nativeDLLAdress, std::vector<BYTE>* buffer, LPCVOID preManagedCallback, LPCVOID postManagedCallback)
{
	if ((currentConfig & ConfigValue) == 0) return;
	PreManagedCallback = (bool(*)(int, float, LPVOID, LPVOID))preManagedCallback;
	PostManagedCallback = (void(*)(int, float, LPVOID, LPVOID))postManagedCallback;
	Helpers::CreateHook(currentConfig, nativeDLLAdress, buffer, &Address, Signature, Name, Detour, (LPVOID*)&Original);
}
