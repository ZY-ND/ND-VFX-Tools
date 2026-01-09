using UnityEngine;
using System.Collections.Generic;

namespace VFXTools.Editor
{
    /// <summary>
    /// 用于持久化存储 VFX Composer 的扫描数据
    /// </summary>
    public class VFXLibraryData : ScriptableObject
    {
        [System.Serializable]
        public class VFXAssetItemData
        {
            public string path; // Prefab 路径
            public string name; // 显示名称
            public GameObject rootPrefab; // 原始 Prefab 引用
            public string childPath; // 子节点路径
            public string type; // 类型
        }

        public List<VFXAssetItemData> items = new List<VFXAssetItemData>();
    }
}