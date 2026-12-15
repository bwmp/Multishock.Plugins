using System.Text.Json.Serialization;

namespace TwitchIntegration.Services;

// Keep metadata with this plugin generation. The process-wide reflection cache retains collectible types.
[JsonSourceGenerationOptions(WriteIndented = true, RespectNullableAnnotations = true)]
[JsonSerializable(typeof(CheerConfig))]
[JsonSerializable(typeof(SubscriptionConfig))]
[JsonSerializable(typeof(FollowConfig))]
[JsonSerializable(typeof(HypeTrainConfig))]
[JsonSerializable(typeof(RedeemConfigRoot))]
[JsonSerializable(typeof(AutoMessageConfig))]
internal partial class TwitchConfigJson : JsonSerializerContext;
