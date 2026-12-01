using UnityEngine;

namespace Surgery
{
    /// <summary>Bounded lifetime, owns its runtime mesh, intentionally has no cutting component.</summary>
    public sealed class DetachedTissuePiece : MonoBehaviour
    {
        SurgeryCuttingSystem owner;
        Mesh ownedMesh;
        internal void ReleaseOwner(){owner=null;}
        public void Initialize(SurgeryCuttingSystem system,Mesh mesh,float lifetime)
        {owner=system;ownedMesh=mesh;Destroy(gameObject,Mathf.Max(1,lifetime));}
        void OnDestroy(){if(owner)owner.PieceDestroyed();if(ownedMesh)Destroy(ownedMesh);}
    }
}
