using System.Text.Json;
using System.Text.Json.Serialization;
using OBSIntegration.Models;

namespace OBSIntegration.Services;

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(ObsMessage<ObsRequestData>))]
[JsonSerializable(typeof(ObsMessage<ObsIdentifyData>))]
[JsonSerializable(typeof(ObsHelloData))]
[JsonSerializable(typeof(ObsIdentifiedData))]
[JsonSerializable(typeof(ObsEventData))]
[JsonSerializable(typeof(SceneChangedEventData))]
[JsonSerializable(typeof(SceneItemEnableStateChangedEventData))]
[JsonSerializable(typeof(InputMuteStateChangedEventData))]
[JsonSerializable(typeof(SourceFilterEnableStateChangedEventData))]
[JsonSerializable(typeof(StreamStateChangedEventData))]
[JsonSerializable(typeof(RecordStateChangedEventData))]
[JsonSerializable(typeof(ObsRequestResponseData))]
[JsonSerializable(typeof(SceneListResponse))]
[JsonSerializable(typeof(List<SceneItemInfo>))]
[JsonSerializable(typeof(List<FilterInfo>))]
[JsonSerializable(typeof(List<InputInfo>))]
[JsonSerializable(typeof(JsonElement))]
internal partial class ObsJson : JsonSerializerContext;
