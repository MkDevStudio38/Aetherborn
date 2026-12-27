using System;
using Aetherborn.Story;

namespace Aetherborn.Castle;

/// <summary>La princesse : captive dans sa cage, puis libre au premier village.</summary>
public partial class Aelis : Figure
{
    public Aelis() { }
    public Aelis(string prompt, Action spoken) : base(Cast.Aelis, prompt, spoken) { }
}
