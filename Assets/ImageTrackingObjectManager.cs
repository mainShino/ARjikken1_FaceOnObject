using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
using TMPro;
using UnityEngine.EventSystems;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif
#if UNITY_EDITOR
using UnityEditor;
#endif

[Serializable]
public enum MarkerType
{
    Dynamic,  // 動的：タップで表示/非表示切り替え
    Static    // 静的：常時表示、タップ無効
}

[Serializable]
public class NameToPrefab
{
    public string name;
    public GameObject prefab;
    [Header("Marker Behavior")]
    public MarkerType markerType = MarkerType.Dynamic;  // デフォルトは動的
}

public class ImageTrackingObjectManager : MonoBehaviour
{
    [HideInInspector]
    public ARTrackedImageManager arTrackedImageManager;

    // マーカー名とプレハブのマッピング
    [HideInInspector, SerializeField]
    public List<NameToPrefab> markerNameToPrefab = new List<NameToPrefab>();

    // 生成したプレハブを管理するDictionary
    private Dictionary<string, GameObject> spawnedObjects = new Dictionary<string, GameObject>();

    // オブジェクト表示切り替え機能
    [Header("Object Visibility Control")]
    [SerializeField] private bool enableTapToToggle = true;  // タップ切り替え機能の有効/無効
    [SerializeField] private bool toggleAllObjects = true;   // true: 全体切り替え, false: 個別切り替え
    
    // 各マーカーのオブジェクト表示状態を管理
    private Dictionary<string, bool> objectVisibilityStates = new Dictionary<string, bool>();
    
    // マーカータイプ管理（動的/静的の判別用）
    private Dictionary<string, MarkerType> markerTypes = new Dictionary<string, MarkerType>();

    // トラッキング状態表示用のUI
    [SerializeField] 
    private TextMeshProUGUI trackingStateText;

    private void UpdateTrackingStateUI(string markerName, TrackingState state)
    {
        if (trackingStateText != null)
        {
            string stateText = "State: ";
            switch (state)
            {
                case TrackingState.Tracking:
                    stateText += "Tracking";
                    break;
                case TrackingState.Limited:
                    stateText += "Limited";
                    break;
                case TrackingState.None:
                    stateText += "No tracking";
                    break;
            }
            trackingStateText.text = $"marker: {markerName}\n{stateText}";
        }
    }

    private void ApplyTransformAdjustments(Transform targetTransform, Vector3 sourcePosition, Vector3 sourceRotation)
    {
        var pos = sourcePosition;
        pos.y += 0.02f;
        targetTransform.position = pos;
        
        var rote = sourceRotation;
        rote.y += 180;
        targetTransform.rotation = Quaternion.Euler(rote);
    }

    void Update()
    {
        // タップ入力チェック（Input System対応 - Android対応）
        if (enableTapToToggle)
        {
            // タッチ状態の詳細ログ（10秒に1回出力して spam を防ぐ）
            if (Time.time % 10.0f < 0.1f && Time.time > 10.0f)
            {
                Debug.Log($"🔍 [UPDATE DEBUG] touchCount={Input.touchCount}, enableTapToToggle={enableTapToToggle}");
            }
            
            if (IsTouchDetected())
            {
                HandleTapInput();
            }
        }
    }

    // Touch入力検知（AndroidとiOS両対応）
    private bool IsTouchDetected()
    {
        // 方法1: 新しいInput System対応チェック
        #if ENABLE_INPUT_SYSTEM
        if (UnityEngine.InputSystem.Touchscreen.current != null)
        {
            var touches = UnityEngine.InputSystem.Touchscreen.current.touches;
            for (int i = 0; i < touches.Count; i++)
            {
                var touch = touches[i];
                if (touch.press.wasPressedThisFrame)
                {
                    Debug.Log("📱 [NEW INPUT SYSTEM] タッチ入力を検知しました!");
                    return true;
                }
            }
        }
        #endif
        
        // 方法2: 従来のInput.touchCount を使用
        if (Input.touchCount > 0)
        {
            Debug.Log($"🔍 [TOUCH DEBUG] touchCount={Input.touchCount}");
            
            for (int i = 0; i < Input.touchCount; i++)
            {
                UnityEngine.Touch touch = Input.GetTouch(i);
                Debug.Log($"🔍 [TOUCH DEBUG] Touch[{i}]: phase={touch.phase}, position={touch.position}");
                
                if (touch.phase == UnityEngine.TouchPhase.Began)
                {
                    Debug.Log("📱 [LEGACY INPUT] タッチ入力を検知しました!");
                    return true;
                }
            }
        }
        
        // 方法3: マウス入力フォールバック（Androidでも動作する場合あり）
        if (Input.GetMouseButtonDown(0))
        {
            // UI上でのタップでないことを確認
            if (EventSystem.current == null || !EventSystem.current.IsPointerOverGameObject())
            {
                Debug.Log("📱 [MOUSE FALLBACK] フォールバック入力を検知しました!");
                return true;
            }
        }
        
        return false;
    }

    void Start()
    {
        // 🔥 変更反映確認用ログ - アプリ起動時に必ず出力
        Debug.Log("🎯 [CHANGE DETECTION] タップ切り替え機能が有効です! - Ver.2025/08/01");
        Debug.Log($"🎯 [CHANGE DETECTION] 設定: enableTapToToggle={enableTapToToggle}, toggleAllObjects={toggleAllObjects}");
        Debug.LogWarning("⚠️ [STARTUP CHECK] ImageTrackingObjectManager.Start()が実行されました!");
        
        // Input System 対応状況をチェック
        #if ENABLE_INPUT_SYSTEM
        Debug.Log("🔧 [INPUT SYSTEM] 新しいInput Systemが有効です");
        if (UnityEngine.InputSystem.Touchscreen.current != null)
        {
            Debug.Log("📱 [INPUT SYSTEM] Touchscreenデバイスが検出されました");
        }
        else
        {
            Debug.LogWarning("⚠️ [INPUT SYSTEM] Touchscreenデバイスが見つかりません");
        }
        #else
        Debug.Log("🔧 [INPUT SYSTEM] レガシーInput Systemを使用中");
        #endif
        
        // 5秒後にもう一度ログ出力（見逃し防止）
        Invoke(nameof(DelayedStartupLog), 5.0f);
    }

    void Awake()
    {
        // Awakeでも確認ログを出力（Startより早く実行される）
        Debug.LogError("🚨 [AWAKE CHECK] ImageTrackingObjectManager.Awake()が実行されました! - 最新版確認");
    }

    private void DelayedStartupLog()
    {
        Debug.Log("🔥 [5秒後確認] タップ切り替え機能が正常に読み込まれています!");
        Debug.Log($"🔥 [5秒後確認] 現在のオブジェクト数: {spawnedObjects.Count}");
    }

    private void HandleTapInput()
    {
        Debug.Log("[TapToggle] 画面タップを検出");
        
        if (toggleAllObjects)
        {
            // 全てのオブジェクトの表示状態をトグル
            ToggleAllObjects();
        }
        else
        {
            // 個別切り替え（最初に見つかったオブジェクトをトグル）
            ToggleFirstVisibleObject();
        }
    }

    private void ToggleAllObjects()
    {
        foreach (var kvp in spawnedObjects)
        {
            string markerName = kvp.Key;
            GameObject obj = kvp.Value;
            
            // 静的マーカーはスキップ
            if (markerTypes.TryGetValue(markerName, out MarkerType type) && type == MarkerType.Static)
            {
                Debug.Log($"[TapToggle] {markerName}: 静的マーカーのためスキップ");
                continue;
            }
            
            // 現在の表示状態を取得（デフォルトはtrue）
            if (!objectVisibilityStates.TryGetValue(markerName, out bool currentState))
            {
                currentState = true;  // 初回は表示状態として扱う
            }
            
            // 状態を反転
            bool newState = !currentState;
            objectVisibilityStates[markerName] = newState;
            
            // オブジェクトの表示状態を更新
            obj.SetActive(newState);
            
            Debug.Log($"[TapToggle] {markerName}: {(currentState ? "表示" : "非表示")} → {(newState ? "表示" : "非表示")} (動的)");
        }
    }

    private void ToggleFirstVisibleObject()
    {
        foreach (var kvp in spawnedObjects)
        {
            string markerName = kvp.Key;
            GameObject obj = kvp.Value;
            
            // 静的マーカーはスキップ
            if (markerTypes.TryGetValue(markerName, out MarkerType type) && type == MarkerType.Static)
            {
                continue;
            }
            
            // 現在表示されているオブジェクトを見つけて切り替え
            if (obj.activeInHierarchy)
            {
                bool currentState = objectVisibilityStates.GetValueOrDefault(markerName, true);
                bool newState = !currentState;
                objectVisibilityStates[markerName] = newState;
                obj.SetActive(newState);
                
                Debug.Log($"[TapToggle] 個別切り替え - {markerName}: {(currentState ? "表示" : "非表示")} → {(newState ? "表示" : "非表示")} (動的)");
                break; // 最初の1つだけ切り替え
            }
        }
    }

    void OnEnable()
    {
        // トラッキングされた画像が変更された際のイベントを登録
        arTrackedImageManager.trackedImagesChanged += OnTrackedImagesChanged;
    }

    void OnDisable()
    {
        // トラッキングされた画像が変更された際のイベントを解除
        arTrackedImageManager.trackedImagesChanged -= OnTrackedImagesChanged;
    }

    // トラッキングされた画像が変更された際の処理
    void OnTrackedImagesChanged(ARTrackedImagesChangedEventArgs eventArgs)
    {
        Debug.Log($"OnTrackedImagesChanged - Added: {eventArgs.added.Count}, Updated: {eventArgs.updated.Count}, Removed: {eventArgs.removed.Count}");
        
        // 追加された画像
        foreach (var trackedImage in eventArgs.added)
        {
            // マーカー名を取得
            var name = trackedImage.referenceImage.name;
            Debug.Log($"新しいマーカーを検出: {name}, トラッキング状態: {trackedImage.trackingState}");
            // マーカー名とプレハブのマッピングからプレハブを取得
            var nameToPrefab = markerNameToPrefab.Find(x => x.name == name);
            if (nameToPrefab?.prefab != null)
            {
                var instance = Instantiate(nameToPrefab.prefab, trackedImage.transform);
                ApplyTransformAdjustments(instance.transform, trackedImage.transform.position, trackedImage.transform.eulerAngles);
                spawnedObjects.Add(name, instance);
                
                // マーカータイプを記録
                markerTypes[name] = nameToPrefab.markerType;
                
                // 新しいオブジェクトは初期状態で表示
                objectVisibilityStates[name] = true;
                
                string typeText = nameToPrefab.markerType == MarkerType.Dynamic ? "動的" : "静的";
                Debug.Log($"[TapToggle] 新しいオブジェクト '{name}' を表示状態で追加 ({typeText})");
            }
        }
        // 更新された画像
        foreach (var trackedImage in eventArgs.updated)
        {
            string name = trackedImage.referenceImage.name;
            Debug.Log($"マーカー更新: {name}, トラッキング状態: {trackedImage.trackingState}, 位置: {trackedImage.transform.position}");

            if (spawnedObjects.TryGetValue(name, out GameObject obj))
            {
                // プレハブの位置と回転を更新
                ApplyTransformAdjustments(obj.transform, trackedImage.transform.position, trackedImage.transform.eulerAngles);

                // マーカータイプに基づく表示制御
                MarkerType markerType = markerTypes.GetValueOrDefault(name, MarkerType.Dynamic);
                
                // トラッキング状態に基づく処理
                switch (trackedImage.trackingState)
                {
                    case TrackingState.Tracking:
                    case TrackingState.Limited:
                        if (markerType == MarkerType.Static)
                        {
                            // 静的マーカーは常に表示
                            obj.SetActive(true);
                        }
                        else
                        {
                            // 動的マーカーはユーザー設定に従う
                            bool userVisibilityState = objectVisibilityStates.GetValueOrDefault(name, true);
                            obj.SetActive(userVisibilityState);
                        }
                        break;

                    case TrackingState.None:
                        // トラッキング失敗時は静的/動的問わず強制非表示
                        obj.SetActive(false);
                        break;
                }
                
                // UI更新
                UpdateTrackingStateUI(name, trackedImage.trackingState);
            }
        }
        // 削除された画像
        foreach (var trackedImage in eventArgs.removed)
        {
            string name = trackedImage.referenceImage.name;
            if (spawnedObjects.TryGetValue(name, out GameObject obj))
            {
                Destroy(obj);
                spawnedObjects.Remove(name);
                
                // 表示状態とマーカータイプもクリーンアップ
                objectVisibilityStates.Remove(name);
                markerTypes.Remove(name);
                
                Debug.Log($"マーカーを削除: {name}");
            }
        }
    }

    // リファレンスライブラリに名前が存在するかチェック
    bool HasNameInReferenceLibrary(IReferenceImageLibrary library, string name)
    {
        for (int i = 0; i < library.count; i++)
        {
            if (library[i].name == name)
            {
                return true;
            }
        }
        return false;
    }
    // マーカー名とプレハブのマッピングを更新
    public void UpdateNameToPrefabMappings()
    {
        if (arTrackedImageManager == null || arTrackedImageManager.referenceLibrary == null)
        {
            return;
        }
        // マーカー名とプレハブのマッピングから存在しないマーカー名を削除
        foreach (var pair in markerNameToPrefab)
        {
            if (!HasNameInReferenceLibrary(arTrackedImageManager.referenceLibrary, pair.name))
            {
                markerNameToPrefab.Remove(pair);
            }
        }
        // ReferenceImageLibraryに登録されているすべてのマーカー名に対して、
        // マーカー名とプレハブのマッピングにマーカー名が登録されていない場合は名前を登録する
        for (int i = 0; i < arTrackedImageManager.referenceLibrary.count; i++)
        {
            var name = arTrackedImageManager.referenceLibrary[i].name;
            if (!markerNameToPrefab.Exists(x => x.name == name))
            {
                markerNameToPrefab.Add(new NameToPrefab { name = name });
            }
        }
    }
}
// カスタムエディタ
#if UNITY_EDITOR
[CustomEditor(typeof(ImageTrackingObjectManager))]
public class ImageTrackingObjectManagerEditor : Editor
{
    bool showNameToPrefabMappings = true;

    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();

        var manager = (ImageTrackingObjectManager)target;
        ARTrackedImageManager newManager = (ARTrackedImageManager)
            EditorGUILayout.ObjectField(
                "AR Tracked Image Manager",
                manager.arTrackedImageManager,
                typeof(ARTrackedImageManager),
                true
            );
        if (newManager != manager.arTrackedImageManager)
        {
            manager.arTrackedImageManager = newManager;
        }
        if (manager.arTrackedImageManager == null)
        {
            EditorGUILayout.HelpBox("Tracked Image Manager is required.", MessageType.Error);
        }
        else
        {
            manager.UpdateNameToPrefabMappings();
            if (manager.markerNameToPrefab.Count == 0)
            {
                EditorGUILayout.HelpBox(
                    "There are no reference images in the Reference Image Library.",
                    MessageType.Warning
                );
            }
            else
            {
                showNameToPrefabMappings = EditorGUILayout.Foldout(
                    showNameToPrefabMappings,
                    new GUIContent("Marker To Prefab", "The mapping from marker name to prefab."),
                    true
                );
                if (showNameToPrefabMappings)
                {
                    EditorGUI.indentLevel++;
                    foreach (var pair in manager.markerNameToPrefab)
                    {
                        EditorGUILayout.BeginHorizontal();
                        EditorGUILayout.Space();
                        EditorGUILayout.LabelField(pair.name, GUILayout.Width(120));
                        var newPrefab = (GameObject)
                            EditorGUILayout.ObjectField(pair.prefab, typeof(GameObject), true, GUILayout.Width(150));
                        if (newPrefab != pair.prefab)
                        {
                            pair.prefab = newPrefab;
                            EditorUtility.SetDirty(manager);
                        }
                        
                        // マーカータイプ選択
                        var newType = (MarkerType)EditorGUILayout.EnumPopup(pair.markerType, GUILayout.Width(80));
                        if (newType != pair.markerType)
                        {
                            pair.markerType = newType;
                            EditorUtility.SetDirty(manager);
                        }
                        
                        EditorGUILayout.EndHorizontal();
                    }
                    EditorGUI.indentLevel--;
                }
            }
        }
    }
}
#endif

