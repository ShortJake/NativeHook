#include "pch.h"
#include "AgentTickHook.h"
using namespace std;

LPCVOID AgentTickHook::Address = 0;
const string AgentTickHook::Name = "AgentTick";
const NativeHookConfiguration AgentTickHook::ConfigValue = Config_AgentTick;
#if EDITOR
void(*AgentTickHook::Original)(LPVOID, float, LPVOID, LPVOID) = 0;
const string AgentTickHook::Signature = "48 8b c4 56 57 41 56 48 81 ec a0 00 00 00 48 c7 40 80 fe ff ff ff";
#else
void(*AgentTickHook::Original)(LPVOID, float) = 0;
const string AgentTickHook::Signature = "48 8b c4 57 41 56 41 57 48 81 ec 90 00 00 00 48 c7 40 90 fe ff ff ff";
#endif
void(*AgentTickHook::ManagedCallback)(int agentObjId, float dt) = 0;
bool(*AgentTickHook::PreManagedCallback)(int agentObjId, float dt) = 0;

#if EDITOR
void AgentTickHook::Detour(LPBYTE agentPtr, float dt, LPVOID debugParam1Ptr, LPVOID debugParam2Ptr)
{
	int agentObjId = *(int*)(agentPtr + RGL_AGENT_obj_id);
	bool runOriginal = true;
	if (PreManagedCallback != 0)
	{
		runOriginal = PreManagedCallback(agentObjId, dt);
	}
	if (runOriginal)
	{
		Original(agentPtr, dt, debugParam1Ptr, debugParam2Ptr);
	}
	if (ManagedCallback != 0)
	{
		ManagedCallback(agentObjId, dt);
	}
}
#else
void AgentTickHook::Detour(LPBYTE agentPtr, float dt)
{
	int agentObjId = *(int*)(agentPtr + RGL_AGENT_obj_id);
	bool runOriginal = true;
	if (PreManagedCallback != 0)
	{
		runOriginal = PreManagedCallback(agentObjId, dt);
	}
	if (runOriginal)
	{
		Original(agentPtr, dt);
	}
	if (ManagedCallback != 0)
	{
		ManagedCallback(agentObjId, dt);
	}
}
#endif

void AgentTickHook::Create(NativeHookConfiguration currentConfig, LPCVOID nativeDLLAdress, std::vector<BYTE>* buffer, LPCVOID managedCallback, LPCVOID preManagedCallback)
{
	if ((currentConfig & ConfigValue) == 0) return;
	ManagedCallback = (void(*)(int, float))managedCallback;
	PreManagedCallback = (bool(*)(int, float))preManagedCallback;
	Helpers::CreateHook(currentConfig, nativeDLLAdress, buffer, &Address, Signature, Name, Detour, (LPVOID*)&Original);
}