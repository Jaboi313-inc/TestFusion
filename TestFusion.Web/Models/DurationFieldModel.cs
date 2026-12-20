using TestFusion.Core.Models;

namespace TestFusion.Web.Models;

public sealed record DurationFieldModel(string FieldName, string LabelKey, int BaseValue, DurationUnit BaseUnit, int MaximumBaseValue, string ErrorKey, bool Compact = false);
