using UnityEngine;
using UnityEditor;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace VFXTools.Editor
{
    public class VFXComposerWindow : EditorWindow
    {
        // ===================================================================================
        // 变量声明
        // ===================================================================================
        private const string ToolVersion = "v0.2.10"; // 版本号
        private List<VFXLibraryData.VFXAssetItemData> _library = new List<VFXLibraryData.VFXAssetItemData>();
        private GameObject _previewStructureRoot; // 预览结构根节点
        private List<GameObject> _composerSlots = new List<GameObject>();
        private List<bool> _slotLocks = new List<bool>(); // 插槽锁定状态
        
        // 预览相关变量
        private GameObject _previewInstance;
        private List<ParticleSystem> _previewParticleSystems = new List<ParticleSystem>(); // 缓存粒子系统以提高性能
        private VFXLibraryData.VFXAssetItemData _currentHoverItem;
        private double _hoverStartTime;
        private const float PreviewDelay = 0.2f; // 悬停延迟时间 (秒)
        private bool _isPreviewing = false;
        private double _lastUpdateTime; // 用于计算 deltaTime

        // 数据持久化路径
        private const string LibraryCachePath = "Assets/VFX Tools/Editor/VFXLibraryCache.asset";
        
        // 生成控制
        private int _generateCount = 3; // 默认生成数量
        
        private Vector2 _scrollPosLibrary;
        private Vector2 _scrollPosComposer;
        private string _searchString = "";
        private string _scanPath = "Assets/VFX Tools"; // 默认扫描路径
        private const string ScanPathPrefsKey = "VFXComposer_ScanPath"; // EditorPrefs 键名
        
        // 拖动调整高度相关变量
        private float _composerHeight = 200f;
        private bool _isResizing = false;
        private float _minComposerHeight = 100f;
        private float _resizeHandleHeight = 5f;

        private GUIStyle _headerStyle;
        private GUIStyle _cardStyle;

        // ===================================================================================
        // 窗口生命周期
        // ===================================================================================
        [MenuItem("Tools/VFX/VFX Composer")]
        public static void ShowWindow()
        {
            GetWindow<VFXComposerWindow>("VFX Composer");
        }

        private void OnEnable()
        {
            // 加载保存的扫描路径
            LoadScanPath();
            
            // 尝试加载缓存的数据
            LoadLibrary();

            // 初始化样式 (在 OnGUI 中加载更安全，这里只是占位)
            if (_composerSlots.Count == 0)
            {
                // 默认添加几个空槽位
                _composerSlots.Add(null);
                _composerSlots.Add(null);
                _composerSlots.Add(null);
            }
            
            // 确保锁状态列表同步
            while (_slotLocks.Count < _composerSlots.Count) _slotLocks.Add(false);
            while (_slotLocks.Count > _composerSlots.Count) _slotLocks.RemoveAt(_slotLocks.Count - 1);
            
            _generateCount = _composerSlots.Count;

            EditorApplication.update += OnEditorUpdate;
        }

        private void OnDisable()
        {
            EditorApplication.update -= OnEditorUpdate;
            ClearPreview();
        }

        private void OnEditorUpdate()
        {
            double currentTime = EditorApplication.timeSinceStartup;
            float deltaTime = (float)(currentTime - _lastUpdateTime);
            _lastUpdateTime = currentTime;

            // 检查是否需要触发预览
            if (_currentHoverItem != null && !_isPreviewing)
            {
                if (currentTime - _hoverStartTime > PreviewDelay)
                {
                    StartPreview(_currentHoverItem);
                }
            }

            // 手动驱动粒子模拟
            if (_isPreviewing && _previewInstance != null)
            {
                // 如果预览对象被意外删除了，清理状态
                if (_previewInstance == null)
                {
                    ClearPreview();
                    return;
                }

                bool needsRepaint = false;

                // 驱动所有粒子系统
                foreach (var ps in _previewParticleSystems)
                {
                    if (ps != null)
                    {
                        // 只有非暂停状态下才模拟，但为了预览我们强制模拟
                        ps.Simulate(deltaTime, true, false);
                        needsRepaint = true;
                    }
                }

                // 如果有变化，强制 SceneView 重绘
                if (needsRepaint)
                {
                    SceneView.RepaintAll();
                }
            }
        }

        private void LoadLibrary()
        {
            var data = AssetDatabase.LoadAssetAtPath<VFXLibraryData>(LibraryCachePath);
            if (data != null)
            {
                _library = new List<VFXLibraryData.VFXAssetItemData>(data.items);
                // 简单验证一下引用是否丢失 (如果删除了Prefab，引用会变成null)
                _library.RemoveAll(x => x.rootPrefab == null);
            }
        }

        private void StartPreview(VFXLibraryData.VFXAssetItemData item)
        {
            ClearPreview(); // 确保旧的已清除

            if (SceneView.lastActiveSceneView == null) return;
            if (item.rootPrefab == null) return;

            // 1. 实例化根 Prefab (不可见，且不保存)
            GameObject rootInstance = (GameObject)PrefabUtility.InstantiatePrefab(item.rootPrefab);
            rootInstance.hideFlags = HideFlags.HideAndDontSave;
            rootInstance.SetActive(false);

            // 2. 找到目标子节点
            Transform targetTransform = string.IsNullOrEmpty(item.childPath) ? rootInstance.transform : rootInstance.transform.Find(item.childPath);

            if (targetTransform != null)
            {
                // 3. 复制目标节点作为预览对象
                _previewInstance = Instantiate(targetTransform.gameObject);
                _previewInstance.hideFlags = HideFlags.HideAndDontSave; // 关键：不污染场景
                _previewInstance.name = $"[PREVIEW] {item.name}";
                
                // 4. 设置位置：相机前方 5 米
                Camera sceneCam = SceneView.lastActiveSceneView.camera;
                if (sceneCam != null)
                {
                    _previewInstance.transform.position = sceneCam.transform.position + sceneCam.transform.forward * 5f;
                    // _previewInstance.transform.rotation = Quaternion.identity; 
                }

                _previewInstance.SetActive(true);

                // 收集所有粒子系统以便每帧驱动
                _previewParticleSystems.Clear();
                _previewInstance.GetComponentsInChildren<ParticleSystem>(true, _previewParticleSystems);

                // 立即播放一次
                foreach(var ps in _previewParticleSystems)
                {
                    ps.Play(true);
                }
                
                // 5. 显示提示
                SceneView.lastActiveSceneView.ShowNotification(new GUIContent($"Previewing: {item.name}"));
            }

            // 6. 销毁临时根节点
            DestroyImmediate(rootInstance);
            
            _isPreviewing = true;
            _lastUpdateTime = EditorApplication.timeSinceStartup; // 重置时间，防止第一帧 delta 过大
        }

        private void ClearPreview()
        {
            if (_previewInstance != null)
            {
                DestroyImmediate(_previewInstance);
                _previewInstance = null;
            }
            _previewParticleSystems.Clear();
            _isPreviewing = false;
        }

        private void LoadScanPath()
        {
            if (EditorPrefs.HasKey(ScanPathPrefsKey))
            {
                _scanPath = EditorPrefs.GetString(ScanPathPrefsKey);
            }
        }

        private void SaveScanPath()
        {
            EditorPrefs.SetString(ScanPathPrefsKey, _scanPath);
        }

        private void SaveLibrary()
        {
            var data = AssetDatabase.LoadAssetAtPath<VFXLibraryData>(LibraryCachePath);
            if (data == null)
            {
                data = ScriptableObject.CreateInstance<VFXLibraryData>();
                // 确保存储目录存在
                string directory = Path.GetDirectoryName(LibraryCachePath);
                if (!Directory.Exists(directory)) Directory.CreateDirectory(directory);
                
                AssetDatabase.CreateAsset(data, LibraryCachePath);
            }

            data.items = new List<VFXLibraryData.VFXAssetItemData>(_library);
            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssets();
        }

        private void OnGUI()
        {
            InitStyles();

            EditorGUILayout.BeginVertical();
            
            // --- 上半部分：组合器 (Composer) ---
            DrawComposerArea();

            DrawSplitLine();

            // --- 下半部分：特效库浏览器 (Library) ---
            DrawLibraryArea();

            EditorGUILayout.EndVertical();
        }

        private void InitStyles()
        {
            if (_headerStyle == null)
            {
                _headerStyle = new GUIStyle(EditorStyles.boldLabel);
                _headerStyle.fontSize = 14;
                _headerStyle.margin = new RectOffset(10, 10, 10, 10);
                _headerStyle.normal.textColor = new Color(0.9f, 0.9f, 0.9f); // 稍微提亮标题
            }
            
            if (_cardStyle == null)
            {
                _cardStyle = new GUIStyle(EditorStyles.helpBox);
                _cardStyle.padding = new RectOffset(10, 10, 10, 10);
                _cardStyle.margin = new RectOffset(5, 5, 5, 5);
            }
        }

        private void DrawSplitLine()
        {
            // 获取一个用于绘制分割线的矩形区域
            Rect resizeRect = GUILayoutUtility.GetRect(GUIContent.none, GUIStyle.none, GUILayout.ExpandWidth(true), GUILayout.Height(_resizeHandleHeight));
            
            // 绘制视觉上的分割线 (居中细线)
            Rect visualLineRect = resizeRect;
            visualLineRect.height = 1;
            visualLineRect.y += (_resizeHandleHeight / 2) - 1;
            EditorGUI.DrawRect(visualLineRect, new Color(0.12f, 0.12f, 0.12f, 1)); // 深灰色分割线

            // 增加交互区域的热区，方便鼠标捕捉
            EditorGUIUtility.AddCursorRect(resizeRect, MouseCursor.ResizeVertical);

            // 处理拖动事件
            if (Event.current.type == EventType.MouseDown && resizeRect.Contains(Event.current.mousePosition))
            {
                _isResizing = true;
            }
            
            if (_isResizing)
            {
                _composerHeight += Event.current.delta.y;
                // 限制高度范围
                _composerHeight = Mathf.Clamp(_composerHeight, _minComposerHeight, position.height - 100);
                
                Repaint(); // 强制重绘以更新布局
            }

            if (Event.current.type == EventType.MouseUp)
            {
                _isResizing = false;
            }
        }

        // ===================================================================================
        // 组合器区域 (Composer Area)
        // ===================================================================================
        private void DrawComposerArea()
        {
            EditorGUILayout.BeginVertical(GUILayout.Height(_composerHeight)); // 使用动态高度
            GUILayout.Label($"VFX Composer (特效组合器) {ToolVersion}", _headerStyle);

            // 控制区域
            EditorGUILayout.BeginHorizontal(EditorStyles.helpBox);
            GUILayout.Label("Settings:", GUILayout.Width(60));
            _generateCount = EditorGUILayout.IntSlider(new GUIContent("Count (数量)", "Number of slots to generate.\n生成插槽的数量。"), _generateCount, 1, 30);
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button(new GUIContent("Random Generate (随机生成)", "Randomly fill all unlocked slots.\n随机填充所有未锁定的插槽。"), GUILayout.Height(30)))
            {
                GenerateRandom();
            }
            if (GUILayout.Button(new GUIContent("Clear All (全部清空)", "Clear all slots and destroy effects.\n清空所有插槽并销毁特效。"), GUILayout.Height(30)))
            {
                for (int i = 0; i < _composerSlots.Count; i++) 
                {
                    if (_composerSlots[i] != null) DestroyImmediate(_composerSlots[i]);
                    _composerSlots[i] = null;
                    _slotLocks[i] = false; // 清空时解锁
                }
            }
            EditorGUILayout.EndHorizontal();

            GUILayout.Label("Slots (组合插槽)", EditorStyles.boldLabel);

            _scrollPosComposer = EditorGUILayout.BeginScrollView(_scrollPosComposer);
            EditorGUILayout.BeginVertical(); // 改为垂直列表布局

            // 确保同步
            while (_slotLocks.Count < _composerSlots.Count) _slotLocks.Add(false);

            for (int i = 0; i < _composerSlots.Count; i++)
            {
                EditorGUILayout.BeginHorizontal(EditorStyles.helpBox, GUILayout.Height(24));
                
                // 1. Lock Icon
                var lockIconName = _slotLocks[i] ? "InspectorLock" : "InspectorLock"; // Unity 默认锁图标只有一种，靠 Toggle 状态区分背景，或者使用不同的图标
                // 为了更好的视觉效果，使用 Toggle
                _slotLocks[i] = GUILayout.Toggle(_slotLocks[i], GUIContent.none, "IN LockButton", GUILayout.Width(20), GUILayout.Height(20));

                // 2. Slot Object
                _composerSlots[i] = (GameObject)EditorGUILayout.ObjectField(_composerSlots[i], typeof(GameObject), false, GUILayout.Height(20));

                // 3. Info (Optional - 如果有内容，显示名字)
                if (_composerSlots[i] != null)
                {
                     // GUILayout.Label(_composerSlots[i].name, EditorStyles.miniLabel);
                }

                GUILayout.FlexibleSpace();

                // 4. Single Refresh
                if (GUILayout.Button(EditorGUIUtility.IconContent("Refresh", "Randomize this slot only.\n仅随机刷新此插槽。"), GUILayout.Width(28), GUILayout.Height(22)))
                {
                    // 即使锁定了，手动点刷新也应该强制刷新，或者提示？
                    // 逻辑：手动操作优先级高于锁，但为了逻辑统一，如果锁了应该提示解锁
                    if (_slotLocks[i])
                    {
                        if (EditorUtility.DisplayDialog("Slot Locked", "This slot is locked. Unlock to refresh?", "Unlock & Refresh", "Cancel"))
                        {
                            _slotLocks[i] = false;
                            RandomizeSlot(i);
                        }
                    }
                    else
                    {
                        RandomizeSlot(i);
                    }
                }

                // 5. Delete/Remove
                if (GUILayout.Button(EditorGUIUtility.IconContent("TreeEditor.Trash", "Remove this slot.\n移除此插槽。"), GUILayout.Width(28), GUILayout.Height(22)))
                {
                    if (_composerSlots[i] != null) DestroyImmediate(_composerSlots[i]);
                    _composerSlots.RemoveAt(i);
                    _slotLocks.RemoveAt(i);
                    i--;
                    _generateCount = _composerSlots.Count;
                }

                EditorGUILayout.EndHorizontal();
            }
            
            EditorGUILayout.EndVertical();
            EditorGUILayout.EndScrollView();
            
            EditorGUILayout.EndVertical();
        }

        private void RandomizeSlot(int index)
        {
            if (_library.Count == 0) return;

            // 确保结构存在
            EnsurePreviewStructure();
            Transform container = GetContainer();

            // 如果插槽已有内容，先销毁旧的
            if (_composerSlots[index] != null)
            {
                DestroyImmediate(_composerSlots[index]);
                _composerSlots[index] = null;
            }

            var randomItem = _library[Random.Range(0, _library.Count)];
            
            // 提取并放入容器
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(randomItem.rootPrefab);
            instance.SetActive(false);
            Transform target = string.IsNullOrEmpty(randomItem.childPath) ? instance.transform : instance.transform.Find(randomItem.childPath);
            if (target != null)
            {
                GameObject extracted = Instantiate(target.gameObject);
                extracted.name = target.name; // 使用原始名称
                
                if (container != null)
                {
                    extracted.transform.SetParent(container, false);
                }
                
                extracted.transform.localPosition = Vector3.zero;
                extracted.SetActive(true);
                _composerSlots[index] = extracted;
            }
            DestroyImmediate(instance);
        }

        private void GenerateRandom()
        {
            if (_library.Count == 0)
            {
                EditorUtility.DisplayDialog("提示 (Hint)", "特效库为空，请先点击 'Scan Library'。\nLibrary is empty. Please scan first.", "OK");
                return;
            }

            // 1. 同步插槽数量
            while (_composerSlots.Count > _generateCount)
            {
                int lastIndex = _composerSlots.Count - 1;
                if (_composerSlots[lastIndex] != null) DestroyImmediate(_composerSlots[lastIndex]);
                _composerSlots.RemoveAt(lastIndex);
                _slotLocks.RemoveAt(lastIndex);
            }
            while (_composerSlots.Count < _generateCount)
            {
                _composerSlots.Add(null);
                _slotLocks.Add(false);
            }

            // 2. 随机填充/替换逻辑
            for (int i = 0; i < _composerSlots.Count; i++)
            {
                // 如果插槽被锁定，且内容不为空，则跳过
                if (_slotLocks[i] && _composerSlots[i] != null) continue;

                RandomizeSlot(i);
            }
        }

        private void EnsurePreviewStructure()
        {
            // 如果根节点被删除了，或者为空，则重建
            if (_previewStructureRoot == null)
            {
                _previewStructureRoot = new GameObject($"VFX_Gen_{System.DateTime.Now:MMdd_HHmmss}");
                
                // 创建空粒子系统 (无效果，无消耗) 并作为容器
                // 参考用户需求：Control_Particle 需要替代掉 Container 层级作为所有粒子效果的父级
                var psGo = new GameObject("Control_Particle");
                psGo.transform.SetParent(_previewStructureRoot.transform, false);
                var ps = psGo.AddComponent<ParticleSystem>();
                
                // 禁用发射和渲染，确保零消耗
                var emission = ps.emission;
                emission.enabled = false;
                var shape = ps.shape;
                shape.enabled = false;
                var renderer = psGo.GetComponent<ParticleSystemRenderer>();
                if (renderer != null) renderer.enabled = false;
                
                ps.Stop();
            }
        }

        private Transform GetContainer()
        {
            if (_previewStructureRoot != null)
            {
                // 查找 Control_Particle 作为容器
                return _previewStructureRoot.transform.Find("Control_Particle");
            }
            return null;
        }

        // ===================================================================================
        // 特效库区域 (Library Area)
        // ===================================================================================
        private void DrawLibraryArea()
        {
            EditorGUILayout.BeginVertical();
            GUILayout.Label("Library Browser (特效库浏览)", _headerStyle);

            // 工具栏 - 扫描路径配置
            EditorGUILayout.BeginHorizontal(EditorStyles.helpBox);
            GUILayout.Label(new GUIContent("Scan Path (扫描路径):", "Specify folders to scan for VFX prefabs. Separate multiple paths with semicolon (;)\n指定要扫描的文件夹。多个路径用分号(;)分隔。"), GUILayout.Width(120));
            _scanPath = EditorGUILayout.TextField(_scanPath);
            
            if (GUILayout.Button(new GUIContent("...", "Browse folder\n浏览文件夹"), GUILayout.Width(30)))
            {
                string selectedPath = EditorUtility.OpenFolderPanel("Select Scan Folder", "Assets", "");
                if (!string.IsNullOrEmpty(selectedPath))
                {
                    // 转换为相对路径
                    string projectPath = System.IO.Path.GetFullPath(Application.dataPath + "/..");
                    if (selectedPath.StartsWith(projectPath))
                    {
                        selectedPath = "Assets" + selectedPath.Substring(Application.dataPath.Length);
                        selectedPath = selectedPath.Replace("\\", "/");
                        _scanPath = selectedPath;
                        SaveScanPath();
                    }
                    else
                    {
                        EditorUtility.DisplayDialog("Invalid Path", "Please select a folder inside the project.\n请选择项目内的文件夹。", "OK");
                    }
                }
            }
            
            // 快速预设按钮
            if (GUILayout.Button(new GUIContent("Assets", "Scan entire Assets folder\n扫描整个 Assets 文件夹"), GUILayout.Width(55)))
            {
                _scanPath = "Assets";
                SaveScanPath();
            }
            
            if (GUILayout.Button(new GUIContent("Selection", "Use selected folder in Project window\n使用项目窗口中选中的文件夹"), GUILayout.Width(65)))
            {
                string selectedFolder = GetSelectedFolderInProjectWindow();
                if (!string.IsNullOrEmpty(selectedFolder))
                {
                    _scanPath = selectedFolder;
                    SaveScanPath();
                }
                else
                {
                    EditorUtility.DisplayDialog("No Selection", "Please select a folder in the Project window.\n请在项目窗口中选择一个文件夹。", "OK");
                }
            }
            
            EditorGUILayout.EndHorizontal();
            
            // 工具栏 - 扫描和搜索
            EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
            if (GUILayout.Button(new GUIContent("Scan (扫描)", "Scan specified folders for VFX prefabs.\n扫描指定目录下的预制体。"), EditorStyles.toolbarButton, GUILayout.Width(100)))
            {
                SaveScanPath(); // 扫描前保存路径
                ScanLibrary();
            }
            
            _searchString = EditorGUILayout.TextField(_searchString, EditorStyles.toolbarSearchField);
            EditorGUILayout.EndHorizontal();

            // 列表显示
            _scrollPosLibrary = EditorGUILayout.BeginScrollView(_scrollPosLibrary);
            
            // 筛选逻辑
            var filteredList = _library;
            if (!string.IsNullOrEmpty(_searchString))
            {
                filteredList = _library.Where(x => x.name.ToLower().Contains(_searchString.ToLower())).ToList();
            }

            if (filteredList.Count == 0)
            {
                GUILayout.Label("未找到特效资源。请点击 'Scan (扫描)' 或清空搜索栏。\nNo assets found. Click 'Scan' or clear search.", EditorStyles.centeredGreyMiniLabel);
            }
            else
            {
                GUILayout.Label($"Found {filteredList.Count} assets", EditorStyles.miniLabel);
                
                bool isHoveringAny = false;
                foreach (var item in filteredList)
                {
                    if (DrawLibraryItem(item)) isHoveringAny = true;
                }
                
                // 如果当前帧没有任何 Item 被悬停，且正在重绘，则清除悬停状态
                if (Event.current.type == EventType.Repaint && !isHoveringAny)
                {
                    _currentHoverItem = null;
                    if (_isPreviewing) ClearPreview();
                }
            }

            EditorGUILayout.EndScrollView();
            EditorGUILayout.EndVertical();
        }

        private void AddToFirstEmptySlot(VFXLibraryData.VFXAssetItemData item)
        {
            // 方案B：智能提取 (Smart Extraction)
            // 不直接实例化整个 Prefab，而是只提取需要的子节点部分
            
            // 1. 实例化根 Prefab 到内存 (不可见)
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(item.rootPrefab);
            instance.SetActive(false); // 避免它运行

            // 2. 找到目标子节点
            Transform targetTransform = string.IsNullOrEmpty(item.childPath) ? instance.transform : instance.transform.Find(item.childPath);
            
            GameObject extractedGo = null;

            if (targetTransform != null)
            {
                // 3. 复制目标节点 (这就切断了与原 Prefab 的连接，变成了纯净的 GameObject)
                extractedGo = Instantiate(targetTransform.gameObject);
                extractedGo.name = item.name; // 保持清晰的命名
                extractedGo.transform.position = Vector3.zero; // 重置位置到原点，方便观察
                
                // 确保它是激活的
                extractedGo.SetActive(true);
            }
            else
            {
                Debug.LogError($"[VFX Composer] Could not find child path '{item.childPath}' in prefab '{item.rootPrefab.name}'");
            }

            // 4. 销毁临时实例
            DestroyImmediate(instance);

            if (extractedGo == null) return;

            // 5. 放入插槽
            bool added = false;
            for (int i = 0; i < _composerSlots.Count; i++)
            {
                if (_composerSlots[i] == null)
                {
                    _composerSlots[i] = extractedGo;
                    added = true;
                    break;
                }
            }
            // 如果满了，添加新槽位
            if (!added)
            {
                _composerSlots.Add(extractedGo);
                _slotLocks.Add(false); // 保持同步
                _generateCount = _composerSlots.Count;
            }
        }

        private bool DrawLibraryItem(VFXLibraryData.VFXAssetItemData item)
        {
            EditorGUILayout.BeginHorizontal(_cardStyle);
            
            // 图标预览 (仍然使用 Root Prefab 的预览，因为子节点没有独立预览图)
            Texture2D icon = AssetPreview.GetAssetPreview(item.rootPrefab);
            if (icon == null) icon = AssetPreview.GetMiniThumbnail(item.rootPrefab);
            GUILayout.Label(icon, GUILayout.Width(40), GUILayout.Height(40));

            // 信息
            EditorGUILayout.BeginVertical();
            GUILayout.Label(new GUIContent(item.name, $"Source: {item.path}\nChild: {item.childPath}"), EditorStyles.boldLabel);
            GUILayout.Label($"类型: {item.type} | 源: {item.rootPrefab.name}", EditorStyles.miniLabel);
            EditorGUILayout.EndVertical();

            GUILayout.FlexibleSpace();

            // 操作按钮
            if (GUILayout.Button(new GUIContent("Ping (定位)", "Ping source prefab in Project window\n在项目视图中定位源 Prefab"), GUILayout.Width(80), GUILayout.Height(40)))
            {
                EditorGUIUtility.PingObject(item.rootPrefab);
            }
            if (GUILayout.Button(new GUIContent("Add (添加)", "Add extracted effect to first empty slot\n提取并添加到第一个空插槽"), GUILayout.Width(80), GUILayout.Height(40)))
            {
                AddToFirstEmptySlot(item);
            }

            EditorGUILayout.EndHorizontal();

            // Hover Logic
            Rect rect = GUILayoutUtility.GetLastRect();
            if (rect.Contains(Event.current.mousePosition))
            {
                if (_currentHoverItem != item)
                {
                    _currentHoverItem = item;
                    _hoverStartTime = EditorApplication.timeSinceStartup;
                    // 如果正在预览别的，先清除，避免混淆
                    if (_isPreviewing) ClearPreview();
                }
                
                // 强制重绘以确保 Update 循环能及时响应
                Repaint();
                
                return true;
            }
            
            return false;
        }

        // ===================================================================================
        // 核心逻辑：扫描 (Scanning)
        // ===================================================================================
        
        /// <summary>
        /// 获取项目窗口中选中的文件夹路径
        /// </summary>
        private string GetSelectedFolderInProjectWindow()
        {
            if (Selection.activeObject != null)
            {
                string path = AssetDatabase.GetAssetPath(Selection.activeObject);
                if (!string.IsNullOrEmpty(path))
                {
                    // 如果选中的是文件夹
                    if (AssetDatabase.IsValidFolder(path))
                    {
                        return path;
                    }
                    // 如果选中的是文件，返回其所在文件夹
                    else
                    {
                        return System.IO.Path.GetDirectoryName(path).Replace("\\", "/");
                    }
                }
            }
            return null;
        }
        
        private void ScanLibrary()
        {
            _library.Clear();
            
            // 支持多路径扫描，用分号分隔
            string[] paths = _scanPath.Split(new char[] { ';', ',' }, System.StringSplitOptions.RemoveEmptyEntries);
            
            // 去除空格并验证路径
            for (int i = 0; i < paths.Length; i++)
            {
                paths[i] = paths[i].Trim();
            }
            
            if (paths.Length == 0)
            {
                EditorUtility.DisplayDialog("Invalid Path", "Please specify at least one scan path.\n请至少指定一个扫描路径。", "OK");
                return;
            }
            
            int validCount = 0;
            int scannedPrefabs = 0;

            // 扫描所有指定路径
            foreach (string scanPath in paths)
            {
                if (!AssetDatabase.IsValidFolder(scanPath))
                {
                    Debug.LogWarning($"[VFX Composer] Invalid folder path: {scanPath}");
                    continue;
                }
                
                string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { scanPath });
                scannedPrefabs += guids.Length;

                foreach (string guid in guids)
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    GameObject rootGo = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                    
                    if (rootGo == null) continue;

                    // 递归扫描所有子节点
                    List<Transform> allChildren = new List<Transform>();
                    rootGo.GetComponentsInChildren<Transform>(true, allChildren); // include inactive

                    foreach (var child in allChildren)
                    {
                        GameObject childGo = child.gameObject;
                        
                        // 检查有效性 (Renderer enabled check)
                        if (IsValidVFXPrefab(childGo, out string type))
                        {
                            // 计算相对于根节点的路径
                            string childPath = GetRelativePath(rootGo.transform, child);
                            string displayName = string.IsNullOrEmpty(childPath) ? rootGo.name : $"{rootGo.name} / {child.name}";

                            _library.Add(new VFXLibraryData.VFXAssetItemData
                            {
                                path = path,
                                name = displayName,
                                rootPrefab = rootGo,
                                childPath = childPath,
                                type = type
                            });
                            validCount++;
                        }
                    }
                }
            }
            
            // 扫描完成后保存数据
            SaveLibrary();

            Debug.Log($"[VFX Composer] Scan Complete. Scanned {scannedPrefabs} prefabs in {paths.Length} folder(s), found {validCount} valid VFX components.");
            EditorUtility.DisplayDialog("Scan Complete", $"扫描完成！\n\n扫描了 {scannedPrefabs} 个预制体\n找到 {validCount} 个有效特效组件\n路径数: {paths.Length}", "OK");
        }

        private string GetRelativePath(Transform root, Transform child)
        {
            if (root == child) return "";
            string path = child.name;
            Transform current = child.parent;
            while (current != null && current != root)
            {
                path = current.name + "/" + path;
                current = current.parent;
            }
            return path;
        }

        private bool IsValidVFXPrefab(GameObject go, out string type)
        {
            type = "Unknown";
            bool hasValidRenderer = false;
            List<string> typesFound = new List<string>();

            // 1. Check ParticleSystem (仅检查当前节点，不再递归)
            var ps = go.GetComponent<ParticleSystem>();
            if (ps != null)
            {
                var renderer = go.GetComponent<ParticleSystemRenderer>();
                if (renderer != null && renderer.enabled && go.activeSelf) 
                {
                    hasValidRenderer = true;
                    typesFound.Add("Particle");
                }
            }

            // 2. Check TrailRenderer
            var tr = go.GetComponent<TrailRenderer>();
            if (tr != null && tr.enabled && go.activeSelf)
            {
                hasValidRenderer = true;
                typesFound.Add("Trail");
            }

            // 3. Check LineRenderer
            var lr = go.GetComponent<LineRenderer>();
            if (lr != null && lr.enabled && go.activeSelf)
            {
                hasValidRenderer = true;
                typesFound.Add("Line");
            }

            if (typesFound.Count > 1) type = "Mixed";
            else if (typesFound.Count == 1) type = typesFound[0];

            return hasValidRenderer;
        }
    }
}
