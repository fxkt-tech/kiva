using UnityEditor;

namespace Kiva.EditorTools
{
    sealed class CharacterRigImporter : AssetPostprocessor
    {
        void OnPreprocessModel()
        {
            if (assetPath != "Assets/LocalAssets/Resources/Laevat/Model.fbx") return;
            // Older local packs ship this rig with Avatar Definition set to None.
            var importer = (ModelImporter)assetImporter;
            importer.animationType = ModelImporterAnimationType.Generic;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        }
    }
}
