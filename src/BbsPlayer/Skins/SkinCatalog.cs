using System;
using System.Collections.Generic;
using System.Linq;

namespace BbsPlayer.Skins
{
    /// <summary>One selectable skin: a stable id (stored in settings), a name for menus, and how to build it.</summary>
    public sealed record SkinInfo(string Id, string Name, Func<SkinContext, ISkin> Create);

    /// <summary>The skins the user can choose from. Adding a skin to the app is one line here.</summary>
    public static class SkinCatalog
    {
        public static SkinInfo Default { get; } = new SkinInfo("default", "Classic", context => new DefaultSkin(context));

        public static IReadOnlyList<SkinInfo> All { get; } = new[]
        {
            Default,
            new SkinInfo(LogoSkin.Id, "Logo", context => new LogoSkin(context)),
        };

        /// <summary>The skin with this id, or the default skin when the id is unknown.</summary>
        public static SkinInfo Find(string? id) => All.FirstOrDefault(skin => skin.Id == id) ?? Default;
    }
}
