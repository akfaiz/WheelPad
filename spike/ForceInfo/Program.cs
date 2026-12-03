// Read-only: lists devices and supported effects. Never acquires the device or creates an effect.
using Vortice.DirectInput;
using var di = DInput.DirectInput8Create();
foreach (var d in di.GetDevices(DeviceClass.GameControl, DeviceEnumerationFlags.AttachedOnly))
{
    Console.WriteLine($"{d.ProductName} product={d.ProductGuid}");
    if (!d.ProductGuid.ToString().StartsWith("0005346e", StringComparison.OrdinalIgnoreCase)) continue;
    using var dev = di.CreateDevice(d.InstanceGuid);
    Console.WriteLine($"  flags={dev.Capabilities.Flags} axes={dev.Capabilities.AxeCount} buttons={dev.Capabilities.ButtonCount}");
    foreach (var o in dev.GetObjects()) if (o.ObjectId.Flags.HasFlag(DeviceObjectTypeFlags.ForceFeedbackActuator)) Console.WriteLine($"  force axis {o.Name} offset={o.Offset} id={(int)o.ObjectId}");
    foreach (var e in dev.GetEffects()) Console.WriteLine($"  effect {e.Name} type={e.Type} static={e.StaticParameters}");
}
static void Dump(Type t) { Console.WriteLine("## " + t.Name); foreach (var m in t.GetMembers(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.DeclaredOnly)) if (m is not System.Reflection.MethodInfo { IsSpecialName: true }) Console.WriteLine("   " + m); }
foreach (var t in new[] { typeof(EffectParameters), typeof(IDirectInputEffect), typeof(ConditionSet), typeof(Condition), typeof(PeriodicForce) }) Dump(t);
foreach (var m in typeof(IDirectInputDevice8).GetMethods().Where(m => m.Name is "CreateEffect" or "SetCooperativeLevel" or "Acquire" or "Unacquire" or "SendForceFeedbackCommand" or "SetDataFormat")) Console.WriteLine(m);
foreach (var t in new[] { typeof(EffectFlags), typeof(CooperativeLevel), typeof(ForceFeedbackCommand), typeof(EffectParameterFlags), typeof(EffectPlayFlags) }) Console.WriteLine($"{t.Name}: {string.Join(",", Enum.GetNames(t))}");
foreach (var p in typeof(EffectGuid).GetFields()) Console.WriteLine(p.Name);
