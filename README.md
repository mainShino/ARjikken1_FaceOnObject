## 概要
ARFoundationとARKitを使用して、マーカー画像に3Dオブジェクトを配置するARアプリケーション

## 機能
- 画像マーカーの認識とトラッキング
- マーカーに対応した3Dオブジェクトの配置
- リアルタイムでのトラッキング状態表示
- マーカーの状態に応じたオブジェクトの表示/非表示

## 技術スタック
- Unity 2022.3 LTS
- AR Foundation 5.2.0
- ARKit (iOS)
- TextMeshPro

## セットアップ方法
1. Unity Hub でプロジェクトを開く
2. AR Foundation と ARKit パッケージが正しくインストールされていることを確認
3. iOS デバイスでビルド・実行

## ファイル構成
- `Assets/ImageTrackingObjectManager.cs`: メインのARトラッキングスクリプト
- `Assets/ReferenceImageLibrary.asset`: ARマーカー画像ライブラリ
- `Assets/Scenes/SampleScene.unity`: メインシーン
- `Assets/Face_*.prefab`: 表示される3Dオブジェクト

## 使用方法
1. アプリを起動
2. カメラを対象のマーカー画像に向ける  
3. マーカーが認識されると3Dオブジェクトが表示される

## 開発環境
- Unity 2022.3 LTS
- Xcode (iOS ビルド用)
- ARKit 対応 iOS デバイス