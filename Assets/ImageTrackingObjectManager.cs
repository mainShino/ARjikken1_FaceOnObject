using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
using TMPro;
#if UNITY_EDITOR
using UnityEditor;
#endif

[Serializable]
public class NameToPrefab
{
    public string name;
    public GameObject prefab;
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
            var prefab = markerNameToPrefab.Find(x => x.name == name)?.prefab;
            if (prefab != null)
            {
                var instance = Instantiate(prefab, trackedImage.transform);
                ApplyTransformAdjustments(instance.transform, trackedImage.transform.position, trackedImage.transform.eulerAngles);
                spawnedObjects.Add(name, instance);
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

                // トラッキング状態に基づく処理
                switch (trackedImage.trackingState)
                {
                    case TrackingState.Tracking:
                    case TrackingState.Limited:
                        obj.SetActive(true);
                        break;

                    case TrackingState.None:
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
                        EditorGUILayout.LabelField(pair.name, GUILayout.Width(150));
                        var newPrefab = (GameObject)
                            EditorGUILayout.ObjectField(pair.prefab, typeof(GameObject), true);
                        if (newPrefab != pair.prefab)
                        {
                            pair.prefab = newPrefab;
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

