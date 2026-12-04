using System.Collections.Generic;
using System.Linq;
using nadena.dev.ndmf;
using UnityEngine;

namespace bHaptics.VRChatAvatar
{
    /// Reports the indicators' Bools to NDMF, so Modular Avatar's parameter usage counts them. In the upload Modular
    /// Avatar reads this list only to rename parameters, so it changes nothing that uploads.
    [ParameterProviderFor(typeof(HapticsSetup))]
    internal class IndicatorParameterProvider : IParameterProvider
    {
        private readonly HapticsSetup setup;

        public IndicatorParameterProvider(HapticsSetup setup)
        {
            this.setup = setup;
        }

        public IEnumerable<ProvidedParameter> GetSuppliedParameters(BuildContext context = null)
        {
            // New objects on every call, since NDMF renames them in place. Hidden: the FX drives them, not menus.
            return IndicatorPlanner.GetBools(setup).Select(name =>
                new ProvidedParameter(name, ParameterNamespace.Animator, setup, NdmfPlugin.Instance, AnimatorControllerParameterType.Bool)
                {
                    WantSynced = true,
                    IsHidden = true,
                }).ToList();
        }
    }
}
