using System.Globalization;
using System.Runtime.InteropServices;
using Microsoft.ML.OnnxRuntime;

namespace NovelForgeEngine.AI;

/// <summary>
/// Discovers available cross-platform ONNX Runtime execution providers (built-in and official plugin EPs),
/// builds fallback candidate chains, and constructs configured <see cref="SessionOptions"/> instances.
/// </summary>
internal static class ExecutionProviderConfigurator
{
    internal const string CpuProviderName = "CPUExecutionProvider";
    internal const string CudaProviderName = "CUDAExecutionProvider";
    internal const string TensorrtProviderName = "TensorrtExecutionProvider";
    internal const string WebGpuProviderName = "WebGpuExecutionProvider";
    internal const string OpenVinoProviderName = "OpenVINOExecutionProvider";

    private static readonly Lock PluginRegistrationLock = new();
    private static readonly Dictionary<string, string> RegisteredPlugins = new(StringComparer.Ordinal);

    /// <summary>
    /// Computes the ordered list of execution provider candidates for the current process and options.
    /// </summary>
    internal static IReadOnlyList<ExecutionProviderKind> GetCandidates(ExecutionProviderOptions options)
    {
        var builtIn = OrtEnv.Instance().GetAvailableProviders();
        bool hasWebGpuPlugin = TryFindBundledPluginLibrary("webgpu") is not null;
        bool hasOpenVinoPlugin = TryFindBundledPluginLibrary("openvino_plugin") is not null;

        return BuildCandidateChain(
            options,
            builtIn,
            hasWebGpuPlugin,
            hasOpenVinoPlugin);
    }

    /// <summary>
    /// Builds the ordered execution provider candidate chain from pre-probed availability inputs.
    /// </summary>
    internal static IReadOnlyList<ExecutionProviderKind> BuildCandidateChain(
        ExecutionProviderOptions options,
        IReadOnlyCollection<string> availableBuiltInProviders,
        bool hasWebGpuPlugin,
        bool hasOpenVinoPlugin)
    {
        if (options.Provider == ExecutionProviderKind.Cpu)
            return [ExecutionProviderKind.Cpu];

        if (options.Provider != ExecutionProviderKind.Auto)
        {
            return options.FallbackToCpu
                ? [options.Provider, ExecutionProviderKind.Cpu]
                : [options.Provider];
        }

        var candidates = new List<ExecutionProviderKind>();

        if (ContainsProvider(availableBuiltInProviders, CudaProviderName))
            candidates.Add(ExecutionProviderKind.Cuda);

        if (hasWebGpuPlugin || ContainsProvider(availableBuiltInProviders, WebGpuProviderName))
            candidates.Add(ExecutionProviderKind.WebGpu);

        if (hasOpenVinoPlugin || ContainsProvider(availableBuiltInProviders, OpenVinoProviderName))
            candidates.Add(ExecutionProviderKind.OpenVino);

        candidates.Add(ExecutionProviderKind.Cpu);
        return candidates;
    }

    /// <summary>
    /// Returns all execution providers discoverable in the current runtime without initializing GPU drivers.
    /// </summary>
    internal static IReadOnlyList<string> GetAvailableExecutionProviders()
    {
        var result = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void AddUnique(string? name)
        {
            if (!string.IsNullOrWhiteSpace(name) && seen.Add(name))
                result.Add(name);
        }

        var env = OrtEnv.Instance();
        foreach (string provider in env.GetAvailableProviders())
            AddUnique(provider);

        foreach (var device in env.GetEpDevices())
            AddUnique(device.EpName);

        if (TryFindBundledPluginLibrary("webgpu") is not null)
            AddUnique(WebGpuProviderName);

        if (TryFindBundledPluginLibrary("openvino_plugin") is not null)
            AddUnique(OpenVinoProviderName);

        AddUnique(CpuProviderName);
        return result;
    }

    /// <summary>
    /// Creates and configures a <see cref="SessionOptions"/> instance for the specified candidate provider.
    /// </summary>
    internal static SessionOptions CreateSessionOptions(
        TranslationOptions options,
        ExecutionProviderKind provider,
        out string activeProviderName)
    {
        var sessionOptions = new SessionOptions
        {
            ExecutionMode = ExecutionMode.ORT_SEQUENTIAL,
            GraphOptimizationLevel = GraphOptimizationLevel.ORT_ENABLE_ALL,
            LogSeverityLevel = OrtLoggingLevel.ORT_LOGGING_LEVEL_ERROR,
            InterOpNumThreads = 1,
        };

        if (options.IntraOpNumThreads > 0)
            sessionOptions.IntraOpNumThreads = options.IntraOpNumThreads;

        try
        {
            var ep = options.ExecutionProvider;
            switch (provider)
            {
                case ExecutionProviderKind.Cpu:
                    activeProviderName = CpuProviderName;
                    break;

                case ExecutionProviderKind.Cuda:
                    ConfigureCuda(sessionOptions, ep);
                    activeProviderName = CudaProviderName;
                    break;

                case ExecutionProviderKind.Tensorrt:
                    ConfigureTensorRt(sessionOptions, ep);
                    activeProviderName = TensorrtProviderName;
                    break;

                case ExecutionProviderKind.WebGpu:
                    ConfigureWebGpu(sessionOptions, ep);
                    activeProviderName = WebGpuProviderName;
                    break;

                case ExecutionProviderKind.OpenVino:
                    ConfigureOpenVino(sessionOptions, ep);
                    activeProviderName = OpenVinoProviderName;
                    break;

                case ExecutionProviderKind.Auto:
                default:
                    throw new ArgumentOutOfRangeException(nameof(provider), provider, "Expected a concrete execution provider.");
            }

            return sessionOptions;
        }
        catch
        {
            sessionOptions.Dispose();
            throw;
        }
    }

    /// <summary>
    /// Validates and returns the device index within <c>[0, deviceCount)</c>.
    /// </summary>
    internal static int SelectDeviceIndex(int deviceCount, int requestedDeviceId)
    {
        if (deviceCount <= 0)
            throw new ArgumentOutOfRangeException(nameof(deviceCount), deviceCount, "At least one device is required.");

        if (requestedDeviceId < 0 || requestedDeviceId >= deviceCount)
        {
            throw new ArgumentOutOfRangeException(
                nameof(requestedDeviceId),
                requestedDeviceId,
                $"Requested device index {requestedDeviceId} is out of range for {deviceCount} available device(s).");
        }

        return requestedDeviceId;
    }

    /// <summary>
    /// Probes standard NativeAOT-safe base and runtime directories for a bundled ONNX Runtime plugin EP binary.
    /// </summary>
    internal static string? TryFindBundledPluginLibrary(string baseLibraryName)
    {
        string fileName = GetPlatformLibraryFileName(baseLibraryName);
        string? rid = GetCurrentRuntimeIdentifier();

        string baseDir = AppContext.BaseDirectory;
        string[] probePaths = rid is not null
            ? [
                Path.Combine(baseDir, fileName),
                Path.Combine(baseDir, "runtimes", rid, "native", fileName),
                Path.Combine(baseDir, "native", fileName),
                Path.Combine(Directory.GetCurrentDirectory(), fileName),
            ]
            : [
                Path.Combine(baseDir, fileName),
                Path.Combine(baseDir, "native", fileName),
                Path.Combine(Directory.GetCurrentDirectory(), fileName),
            ];

        foreach (string path in probePaths)
        {
            if (File.Exists(path))
                return Path.GetFullPath(path);
        }

        return null;
    }

    private static void ConfigureCuda(SessionOptions sessionOptions, ExecutionProviderOptions ep)
    {
        var builtIn = OrtEnv.Instance().GetAvailableProviders();
        if (!ContainsProvider(builtIn, CudaProviderName))
        {
            throw new InvalidOperationException(
                "CUDAExecutionProvider is not available in this build. Rebuild with -p:OnnxRuntimeBackend=cuda or -p:OnnxRuntimeBackend=all.");
        }

        if (ep.GpuMemoryLimitMb is > 0 || ep.ProviderOptions is { Count: > 0 })
        {
            using var cudaOptions = new OrtCUDAProviderOptions();
            var dict = BuildDeviceAndMemoryOptions(ep);
            cudaOptions.UpdateOptions(dict);
            sessionOptions.AppendExecutionProvider_CUDA(cudaOptions);
        }
        else
        {
            sessionOptions.AppendExecutionProvider_CUDA(ep.DeviceId);
        }
    }

    private static void ConfigureTensorRt(SessionOptions sessionOptions, ExecutionProviderOptions ep)
    {
        if (ep.GpuMemoryLimitMb is > 0 || ep.ProviderOptions is { Count: > 0 })
        {
            using var trtOptions = new OrtTensorRTProviderOptions();
            var dict = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["device_id"] = ep.DeviceId.ToString(CultureInfo.InvariantCulture),
            };
            MergeOptions(dict, ep.ProviderOptions);
            trtOptions.UpdateOptions(dict);
            sessionOptions.AppendExecutionProvider_Tensorrt(trtOptions);
        }
        else
        {
            sessionOptions.AppendExecutionProvider_Tensorrt(ep.DeviceId);
        }

        // Best-effort CUDA fallback so operators unsupported by TensorRT stay on the GPU.
        try
        {
            sessionOptions.AppendExecutionProvider_CUDA(ep.DeviceId);
        }
        catch (OnnxRuntimeException)
        {
        }
    }

    private static void ConfigureWebGpu(SessionOptions sessionOptions, ExecutionProviderOptions ep)
    {
        string? libraryPath = TryFindBundledPluginLibrary("webgpu");
        if (string.IsNullOrWhiteSpace(libraryPath) || !File.Exists(libraryPath))
        {
            throw new FileNotFoundException(
                "WebGPU plugin EP library was not found. Rebuild with -p:OnnxRuntimeBackend=webgpu or -p:OnnxRuntimeBackend=all.",
                libraryPath);
        }

        var env = OrtEnv.Instance();
        RegisterPluginLibraryOnce("novelforge_webgpu_ep", libraryPath);

        var device = SelectMatchingEpDevice(env, WebGpuProviderName, ep.DeviceId, preferredType: OrtHardwareDeviceType.GPU, allowSingleDeviceIndexOverride: true);

        // Do not enable enableGraphCapture by default because MarianMT runs with dynamic sequence/batch shapes.
        var dict = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["deviceId"] = ep.DeviceId.ToString(CultureInfo.InvariantCulture),
            ["powerPreference"] = "high-performance",
        };
        MergeOptions(dict, ep.ProviderOptions);

        sessionOptions.AppendExecutionProvider(env, [device], dict);
    }

    private static void ConfigureOpenVino(SessionOptions sessionOptions, ExecutionProviderOptions ep)
    {
        string? libraryPath = TryFindBundledPluginLibrary("openvino_plugin");
        if (!string.IsNullOrWhiteSpace(libraryPath) && File.Exists(libraryPath))
        {
            var env = OrtEnv.Instance();
            RegisterPluginLibraryOnce("novelforge_openvino_ep", libraryPath);

            var device = SelectOpenVinoDevice(env, OpenVinoProviderName, ep.DeviceType, ep.DeviceId);

            var dict = new Dictionary<string, string>(StringComparer.Ordinal);
            if (!string.IsNullOrWhiteSpace(ep.DeviceType))
                dict["device_type"] = ep.DeviceType;
            MergeOptions(dict, ep.ProviderOptions);

            sessionOptions.AppendExecutionProvider(env, [device], dict);
            return;
        }

        if (ContainsProvider(OrtEnv.Instance().GetAvailableProviders(), OpenVinoProviderName))
        {
            sessionOptions.AppendExecutionProvider_OpenVINO(ep.DeviceType ?? string.Empty);
            return;
        }

        throw new InvalidOperationException(
            "OpenVINOExecutionProvider is not available in this build. Rebuild with -p:OnnxRuntimeBackend=openvino or -p:OnnxRuntimeBackend=all.");
    }

    private static OrtEpDevice SelectMatchingEpDevice(
        OrtEnv env,
        string providerName,
        int deviceId,
        OrtHardwareDeviceType? preferredType,
        bool allowSingleDeviceIndexOverride)
    {
        var matches = env.GetEpDevices()
            .Where(d => d.EpName.Equals(providerName, StringComparison.OrdinalIgnoreCase))
            .OrderBy(d => preferredType.HasValue && d.HardwareDevice.Type == preferredType.Value ? 0 : 1 + GetDevicePriority(d.HardwareDevice.Type))
            .ToList();

        if (matches.Count == 0)
            throw new InvalidOperationException($"No execution provider device found for '{providerName}'.");

        if (matches.Count == 1 && allowSingleDeviceIndexOverride)
            return matches[0];

        return matches[SelectDeviceIndex(matches.Count, deviceId)];
    }

    private static OrtEpDevice SelectOpenVinoDevice(
        OrtEnv env,
        string providerName,
        string? deviceType,
        int deviceId)
    {
        var matches = env.GetEpDevices()
            .Where(d => d.EpName.Equals(providerName, StringComparison.OrdinalIgnoreCase))
            .ToList();

        if (matches.Count == 0)
            throw new InvalidOperationException($"No execution provider device found for '{providerName}'.");

        if (!string.IsNullOrWhiteSpace(deviceType))
        {
            OrtHardwareDeviceType? targetType = ParseHardwareDeviceType(deviceType);
            if (targetType.HasValue)
            {
                var typed = matches.Where(d => d.HardwareDevice.Type == targetType.Value).ToList();
                if (typed.Count > 0)
                    return typed.Count == 1 ? typed[0] : typed[SelectDeviceIndex(typed.Count, deviceId)];
            }
        }

        var ordered = matches
            .OrderBy(static d => GetDevicePriority(d.HardwareDevice.Type))
            .ToList();

        return ordered.Count == 1 ? ordered[0] : ordered[SelectDeviceIndex(ordered.Count, deviceId)];
    }

    private static OrtHardwareDeviceType? ParseHardwareDeviceType(string deviceType)
    {
        string normalized = deviceType.Trim().ToUpperInvariant();
        if (normalized.StartsWith("GPU", StringComparison.Ordinal))
            return OrtHardwareDeviceType.GPU;
        if (normalized.StartsWith("NPU", StringComparison.Ordinal))
            return OrtHardwareDeviceType.NPU;
        if (normalized.StartsWith("CPU", StringComparison.Ordinal))
            return OrtHardwareDeviceType.CPU;
        return null;
    }

    private static int GetDevicePriority(OrtHardwareDeviceType deviceType) => deviceType switch
    {
        OrtHardwareDeviceType.GPU => 0,
        OrtHardwareDeviceType.NPU => 1,
        OrtHardwareDeviceType.CPU => 2,
        _ => 3,
    };

    private static string RegisterPluginLibraryOnce(string registrationPrefix, string libraryPath)
    {
        string fullPath = Path.GetFullPath(libraryPath);
        lock (PluginRegistrationLock)
        {
            if (RegisteredPlugins.TryGetValue(fullPath, out string? existingName))
                return existingName;

            string registrationName = $"{registrationPrefix}_{RegisteredPlugins.Count}";
            OrtEnv.Instance().RegisterExecutionProviderLibrary(registrationName, fullPath);
            RegisteredPlugins[fullPath] = registrationName;
            return registrationName;
        }
    }

    private static Dictionary<string, string> BuildDeviceAndMemoryOptions(ExecutionProviderOptions ep)
    {
        var dict = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["device_id"] = ep.DeviceId.ToString(CultureInfo.InvariantCulture),
        };

        if (ep.GpuMemoryLimitMb is > 0)
        {
            long limitBytes = checked(ep.GpuMemoryLimitMb.Value * 1024L * 1024L);
            dict["gpu_mem_limit"] = limitBytes.ToString(CultureInfo.InvariantCulture);
        }

        MergeOptions(dict, ep.ProviderOptions);
        return dict;
    }

    private static void MergeOptions(Dictionary<string, string> destination, IReadOnlyDictionary<string, string>? source)
    {
        if (source is null)
            return;

        foreach (var (key, value) in source)
            destination[key] = value;
    }

    private static bool ContainsProvider(IReadOnlyCollection<string> providers, string name)
    {
        foreach (string provider in providers)
        {
            if (provider.Equals(name, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    private static string GetPlatformLibraryFileName(string baseLibraryName)
    {
        if (OperatingSystem.IsWindows())
            return $"onnxruntime_providers_{baseLibraryName}.dll";
        if (OperatingSystem.IsMacOS())
            return $"libonnxruntime_providers_{baseLibraryName}.dylib";
        return $"libonnxruntime_providers_{baseLibraryName}.so";
    }

    private static string? GetCurrentRuntimeIdentifier()
    {
        string? osPrefix = OperatingSystem.IsWindows()
            ? "win"
            : OperatingSystem.IsLinux()
                ? "linux"
                : OperatingSystem.IsMacOS()
                    ? "osx"
                    : null;

        string? arch = RuntimeInformation.ProcessArchitecture switch
        {
            Architecture.X64 => "x64",
            Architecture.Arm64 => "arm64",
            _ => null,
        };

        return osPrefix is not null && arch is not null ? $"{osPrefix}-{arch}" : null;
    }
}
