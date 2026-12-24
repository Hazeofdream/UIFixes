using System.Reflection;
using EFT.UI.WeaponModding;
using SPTushonka.Reflection.Il2Cpp;
using SPTushonka.Reflection.Patching;

namespace UIFixes;

public static class WeaponPreviewPatches
{
    public static void Enable()
    {
        new WeaponPreviewCameraNearClipPatch().Enable();
    }

    public class WeaponPreviewCameraNearClipPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            // this is called when WeaponPreview is opened and fully initialized,
            // WeaponPreview is used both by weapon modding screen, edit build screen, and item overview
            return Il2CppMethods.ByNativeName(typeof(WeaponPreview.__c__DisplayClass23_0), "<SetupItemPreview>g__ObjectsLoaded|1");
        }

        [PatchPostfix]
        public static void Postfix(WeaponPreview.__c__DisplayClass23_0 __instance)
        {
            __instance.__4__this.WeaponPreviewCamera.nearClipPlane = 0.01f;
        }
    }
}
