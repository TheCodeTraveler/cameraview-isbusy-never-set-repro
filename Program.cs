using Mono.Cecil;
using Mono.Cecil.Cil;

const int setOnEveryDevicePlatform = 0;
const int setOnNoDevicePlatform = 1;
const int checkFailed = 2;

if (args.Length is 0 or > 2)
{
	Console.WriteLine("Usage: dotnet run -- <IsBusy|IsAvailable> [folder with one sub-folder per target framework]");
	return checkFailed;
}

var propertyName = args[0];
var assembliesFolder = args.Length is 2 ? args[1] : Path.Combine(AppContext.BaseDirectory, "camera");
var assemblyPaths = Directory.GetFiles(assembliesFolder, "CommunityToolkit.Maui.Camera.dll", SearchOption.AllDirectories).Order(StringComparer.Ordinal).ToArray();

var devicePlatformCount = 0;
var devicePlatformsThatSetTheProperty = 0;

foreach (var assemblyPath in assemblyPaths)
{
	var targetFramework = Path.GetFileName(Path.GetDirectoryName(assemblyPath)) ?? string.Empty;
	using var assembly = AssemblyDefinition.ReadAssembly(assemblyPath);

	var methodsThatSetTheProperty = FindMethodsThatSet(assembly.MainModule, propertyName);

	Console.WriteLine($"{targetFramework}: {methodsThatSetTheProperty.Count} method(s) set CameraView.{propertyName}");
	foreach (var method in methodsThatSetTheProperty)
	{
		Console.WriteLine($"    {method.DeclaringType.FullName}.{method.Name}");
	}

	// The assembly without a platform suffix (net11.0) has no camera code, so it does not count
	if (targetFramework.Contains('-'))
	{
		devicePlatformCount++;
		devicePlatformsThatSetTheProperty += methodsThatSetTheProperty.Count > 0 ? 1 : 0;
	}
}

if (devicePlatformCount is 0)
{
	Console.WriteLine($"FAILED: no platform assembly found in {assembliesFolder}");
	return checkFailed;
}

Console.WriteLine($"RESULT: {propertyName} is set on {devicePlatformsThatSetTheProperty} of {devicePlatformCount} device platforms");

return devicePlatformsThatSetTheProperty == devicePlatformCount ? setOnEveryDevicePlatform
	: devicePlatformsThatSetTheProperty is 0 ? setOnNoDevicePlatform
	: checkFailed;

// CameraView's property is read-only, so there are two ways to set it: the internal setter of ICameraView, and the private BindablePropertyKey
static List<MethodDefinition> FindMethodsThatSet(ModuleDefinition module, string propertyName)
{
	var setterName = $"set_{propertyName}";
	var propertyKeyName = $"{char.ToLowerInvariant(propertyName[0])}{propertyName[1..]}PropertyKey";

	var cameraViewInterface = module.GetType("CommunityToolkit.Maui.Core.ICameraView");
	var cameraView = module.GetType("CommunityToolkit.Maui.Views.CameraView");

	if (!cameraViewInterface.Methods.Any(method => method.Name == setterName) || !cameraView.Fields.Any(field => field.Name == propertyKeyName))
	{
		throw new InvalidOperationException($"{module.Name} has no settable property named {propertyName}");
	}

	return [.. module.GetTypes()
		.SelectMany(type => type.Methods)
		.Where(method => method.HasBody && method.Body.Instructions.Any(instruction => CallsTheSetter(instruction) || UsesTheKeyOutsideTheSetter(method, instruction)))];

	bool CallsTheSetter(Instruction instruction) => instruction.Operand is MethodReference calledMethod
		&& calledMethod.Name == setterName
		&& calledMethod.DeclaringType.FullName == cameraViewInterface.FullName;

	// The static constructor uses the key only to publish the public BindableProperty, and the setter itself is counted through its callers
	bool UsesTheKeyOutsideTheSetter(MethodDefinition method, Instruction instruction) => instruction.Operand is FieldReference usedField
		&& usedField.Name == propertyKeyName
		&& usedField.DeclaringType.FullName == cameraView.FullName
		&& !method.IsConstructor
		&& !method.Name.EndsWith($".{setterName}", StringComparison.Ordinal);
}
