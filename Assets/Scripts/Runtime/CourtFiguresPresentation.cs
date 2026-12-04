using AreArpg.Core;
using UnityEngine;

namespace AreArpg.UnityClient
{
    public sealed partial class ArenaRuntime
    {
        private Animator _serachAnimator;
        private AschenvogtPresentation _vogtPresentation;

        private void PlaceSerach(Transform scenery)
        {
            Transform old = scenery.Find("Art_EntryCourtWorld/Glockenhof/Dochtpilger");
            var figure = new GameObject("Serach Vey").transform;
            figure.SetParent(scenery, false);
            float x = CourtLore.SerachXmm * .001f, z = CourtLore.SerachZmm * .001f;
            figure.position = old ? old.position : new Vector3(x, CourtLayout.HeightMm(CourtLore.SerachXmm, CourtLore.SerachZmm) * .001f, z);
            if (old) figure.rotation = old.rotation;
            if (!PassiveArtVisuals.TryBind(figure, "Serach_Pilgerkutte"))
            {
                Destroy(figure.gameObject);
                return;
            }
            _serachAnimator = figure.GetComponentInChildren<Animator>();
            if (old) old.gameObject.SetActive(false);
        }

        private void GreetAtCourt()
        {
            if (!_serachAnimator) return;
            var figure = _serachAnimator.transform.parent;
            var facing = new Vector3(_game.PlayerXmm * .001f - figure.position.x, 0f, _game.PlayerZmm * .001f - figure.position.z);
            if (facing.sqrMagnitude > .001f) figure.rotation = Quaternion.LookRotation(facing);
            _serachAnimator.SetTrigger("AN_Dochtpilger_Greet");
        }
    }
}
