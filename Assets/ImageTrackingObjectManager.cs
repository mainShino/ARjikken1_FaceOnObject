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
    [SerializeField] private bool toggleAllObjects = false;   // true: 全体切り替え, false: 個別切り替え
    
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
        // タップ入力チェック
        if (enableTapToToggle && IsTouchDetected())
        {
            HandleTapInput();
        }
    }

    // Touch入力検知（AndroidとiOS両対応）
    private bool IsTouchDetected()
    {
        // 新しいInput System対応
        #if ENABLE_INPUT_SYSTEM
        if (UnityEngine.InputSystem.Touchscreen.current != null)
        {
            var touches = UnityEngine.InputSystem.Touchscreen.current.touches;
            for (int i = 0; i < touches.Count; i++)
            {
                var touch = touches[i];
                if (touch.press.wasPressedThisFrame)
                {
                    return true;
                }
            }
        }
        #endif
        
        // 従来のInput.touchCount を使用
        if (Input.touchCount > 0)
        {
            for (int i = 0; i < Input.touchCount; i++)
            {
                UnityEngine.Touch touch = Input.GetTouch(i);
                if (touch.phase == UnityEngine.TouchPhase.Began)
                {
                    return true;
                }
            }
        }
        
        // マウス入力フォールバック
        if (Input.GetMouseButtonDown(0))
        {
            // UI上でのタップでないことを確認
            if (EventSystem.current == null || !EventSystem.current.IsPointerOverGameObject())
            {
                return true;
            }
        }
        
        return false;
    }

    void Start()
    {
        // 初期化処理のみ
    }

    private void HandleTapInput()
    {
        if (toggleAllObjects)
        {
            ToggleAllObjects();
        }
        else
        {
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
                continue;
            }
            
            // 現在の表示状態を取得（デフォルトはtrue）
            if (!objectVisibilityStates.TryGetValue(markerName, out bool currentState))
            {
                currentState = true;
            }
            
            // 状態を反転
            bool newState = !currentState;
            objectVisibilityStates[markerName] = newState;
            obj.SetActive(newState);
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
        // 追加された画像
        foreach (var trackedImage in eventArgs.added)
        {
            var name = trackedImage.referenceImage.name;
            var nameToPrefab = markerNameToPrefab.Find(x => x.name == name);
            if (nameToPrefab?.prefab != null)
            {
                var instance = Instantiate(nameToPrefab.prefab, trackedImage.transform);
                ApplyTransformAdjustments(instance.transform, trackedImage.transform.position, trackedImage.transform.eulerAngles);
                spawnedObjects.Add(name, instance);
                
                // マーカータイプを記録
                markerTypes[name] = nameToPrefab.markerType;
                objectVisibilityStates[name] = true;
            }
        }
        
        // 更新された画像
        foreach (var trackedImage in eventArgs.updated)
        {
            string name = trackedImage.referenceImage.name;
            if (spawnedObjects.TryGetValue(name, out GameObject obj))
            {
                ApplyTransformAdjustments(obj.transform, trackedImage.transform.position, trackedImage.transform.eulerAngles);

                MarkerType markerType = markerTypes.GetValueOrDefault(name, MarkerType.Dynamic);
                
                switch (trackedImage.trackingState)
                {
                    case TrackingState.Tracking:
                    case TrackingState.Limited:
                        if (markerType == MarkerType.Static)
                        {
                            obj.SetActive(true);
                        }
                        else
                        {
                            bool userVisibilityState = objectVisibilityStates.GetValueOrDefault(name, true);
                            obj.SetActive(userVisibilityState);
                        }
                        break;

                    case TrackingState.None:
                        obj.SetActive(false);
                        break;
                }
                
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
                objectVisibilityStates.Remove(name);
                markerTypes.Remove(name);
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

