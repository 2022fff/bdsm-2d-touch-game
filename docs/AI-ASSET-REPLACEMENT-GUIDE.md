# AIアセット差し替えガイド

本プロジェクトは、プレースホルダー図形・合成音声から **AI生成イラスト（パーツ分割PNG/PSD）・衣装/マスク画像・AIボイス/SE** へ、プログラムを一切変更せずに差し替えられるように設計されています。

---

## 1. マスターキャンバス＆統一アート基準

全ポーズ・全衣装・全マスク間でズレなく合成・切り替えするため、生成および書き出し時に以下の基準を統一してください。

| 項目 | 統一基準 |
| :--- | :--- |
| **マスター解像度** | `2048 × 3072` px（縦長 2:3、`PoseProfileData.MasterCanvasSize` と一致） |
| **キャラクター基準** | リアル寄り・スレンダーな日本人美人、頭身（約7〜7.5頭身）・骨格比率・肌トーンを全4ポーズで統一 |
| **ライティング** | 正面ソフトライト統一（強い片側影・逆光・環境色かぶりを避けるとシェーダーの紅潮・濡れツヤ・陰影と自然に馴染む） |
| **書き出し形式** | 背景透過 PNG（32bit RGBA）またはレイヤー維持 PSD（Unity 2D PSD Importer 使用時） |
| **Unity Texture Importer 設定** | `Texture Type: Sprite (2D and UI)` / `Sprite Mode: Single` / `Pixels Per Unit: 100` / `Alpha Is Transparency: ON` / `Generate Mip Maps: OFF` |

> **ポイント**: パーツごとに切り出したPNGを使う場合、各パーツの回転軸（Pivot）を関節側（腕なら肩、脚なら股関節、頭なら首元）に合わせると `BodyBoneDriver` の呼吸・もがき・脱力モーションが自然に見えます。

---

## 2. 4ポーズ別のパーツ分割レイヤー名・アンカー一覧

### 2.1 対応する4ポーズとプレハブ／プロファイル

| PoseId | 用途・シルエット | 腕拘束 (`ArmsRestrainedByPose`) | 脚拘束 (`LegsRestrainedByPose`) | プロファイル／プレハブパス |
| :--- | :--- | :---: | :---: | :--- |
| `XFrameRestraint` | X字拘束（大の字・四肢固定） | `true` | `true` | `Assets/_Project/Data/Poses/PoseProfile_XFrameRestraint.asset`<br>`Assets/_Project/Prefabs/Poses/Pose_XFrameRestraint.prefab` |
| `ChairSpread` | 拘束椅子・開脚固定 | `true` | `true` | `Assets/_Project/Data/Poses/PoseProfile_ChairSpread.asset`<br>`Assets/_Project/Prefabs/Poses/Pose_ChairSpread.prefab` |
| `StandingRestraint` | 立位拘束（頭上／背面手首固定、脚は自由） | `true` | `false` | `Assets/_Project/Data/Poses/PoseProfile_StandingRestraint.asset`<br>`Assets/_Project/Prefabs/Poses/Pose_StandingRestraint.prefab` |
| `FreeStanding` | 自由立位（四肢自由・マスク縁掴みもがきIK対応） | `false` | `false` | `Assets/_Project/Data/Poses/PoseProfile_FreeStanding.asset`<br>`Assets/_Project/Prefabs/Poses/Pose_FreeStanding.prefab` |

ポーズ切り替えは `PoseRigController` が行い、生理パラメータ・装備・マスク内部・残留液・装着ローターは一切リセットされません。

### 2.2 必須パーツ分割レイヤー名（基本体幹＋多関節四肢・5本指）

各ポーズプレハブ内のオブジェクト名（`BodyBoneDriver` / `FacialRigController` / `AdultVfxController` が自動探索する名前）を厳密に維持してください。

#### 体幹・頭部ベース（8パーツ）

| レイヤー／オブジェクト名 | 親階層 | 既定 Sorting Order | 紐づく `BodyZone` | 役割・注意点 |
| :--- | :--- | :---: | :--- | :--- |
| `Head` | `Neck` | `18` | `Head` | 頭部ベース・首振り／脱力回転の軸 |
| `FaceBase` | `Head` | `20` | `Face` | 素顔ベース（独立表情パーツ群の親・従来の一枚絵表情差し替えにも対応） |
| `Hair` | `Head` | `16` | — | 髪パーツ（肌シェーダー対象から自動除外される） |
| `Torso` | `Waist` | `12` | `Torso` | 胴体・呼吸上下動と絶頂反りの中心 |
| `BreastLeft` | `Torso` | `15` | `ChestLeft` | 左胸・呼吸揺れ＆ローター装着ポイント |
| `BreastRight` | `Torso` | `15` | `ChestRight` | 右胸・呼吸揺れ＆ローター装着ポイント |
| `Waist` | `Pelvis` | `10` | `Waist` | 腰・おねだり腰揺れ＆もがき軸 |
| `Crotch` | `Pelvis` | `11` | `Crotch` | 股間・挿入＆愛液残留ポイント |

#### 多関節の腕・手・5本指／脚・膝・足首（2ボーン2D IK対応）

各関節パーツの Pivot は関節側（上端付近：`UpperArm`/`Forearm`/`Thigh`/`Shin` は `(0.5, 0.90)`、`Hand`/`Foot` は `(0.5, 0.85)`、`Finger` は `(0.5, 0.88)`）に設定してください。`BodyBoneDriver` は旧単一パーツ名（`ArmLeft`/`ArmRight`/`LegLeft`/`LegRight`）にも後方互換フォールバックします。

| レイヤー／オブジェクト名 | 親階層 | 既定 Sorting Order | 紐づく `BodyZone` | 役割・注意点 |
| :--- | :--- | :---: | :--- | :--- |
| `UpperArmL` / `UpperArmR` | `Torso` | `8` | `ArmLeft` / `ArmRight` | 上腕（肩関節を軸に2ボーンIK回転） |
| `ElbowL` / `ElbowR` | `UpperArmL` / `UpperArmR` | — | — | 肘関節ピボットノード |
| `ForearmL` / `ForearmR` | `ElbowL` / `ElbowR` | `9` | `ArmLeft` / `ArmRight` | 前腕（肘の曲げ伸ばし・マスク縁掴み引き寄せ） |
| `WristL` / `WristR` | `ForearmL` / `ForearmR` | — | — | 手首関節ピボットノード |
| `HandL` / `HandR` | `WristL` / `WristR` | `28` | — | 手のひら（顔パーツ・マスク縁より手前に描画） |
| `Finger_Thumb`, `Finger_Index`, `Finger_Middle`, `Finger_Ring`, `Finger_Pinky` | `HandL` / `HandR` | `29` | — | 5本指・基節骨（MCP）。親指は `Finger_Thumb_Distal`（IP）、他4指は `Finger_<Name>_Mid`（PIP, order `30`）→ `Finger_<Name>_Distal`（DIP, order `31`）の多関節階層で握り込み・マスク引っ掻き鉤指・失神脱力を自動制御（単節のみの旧構成にも後方互換） |
| `ThighL` / `ThighR` | `Pelvis` | `7` | `LegLeft` / `LegRight` | 太もも（股関節を軸に2ボーンIK回転） |
| `KneeL` / `KneeR` | `ThighL` / `ThighR` | — | — | 膝関節ピボットノード |
| `ShinL` / `ShinR` | `KneeL` / `KneeR` | `7` | `LegLeft` / `LegRight` | すね（痙攣・脱力時の膝折れ表現） |
| `AnkleL` / `AnkleR` | `ShinL` / `ShinR` | — | — | 足首関節ピボットノード |
| `FootL` / `FootR` | `AnkleL` / `AnkleR` | `6` | — | 足先（絶頂時のつま先伸び・脱力時の垂れ） |

> 判定専用の空ノード `Neck` (`BodyZone.Neck`)、`EyesZone` (`BodyZone.Eyes`)、`MouthZone` (`BodyZone.Mouth`) の計3つを含め、全14部位の `BodyZoneHitbox` が各プレハブに配置されています。イラスト差し替え時はそれぞれの `BoxCollider2D` / `CircleCollider2D` の位置とサイズを新しい輪郭に合わせて微調整してください。

### 2.3 独立可動・表情パーツレイヤー名（`FacialRigController`）＆表情差分（10種）

`FaceBase` 配下に以下の独立パーツを配置すると、`FacialRigController` が眉・まぶた・眼球/視線追従・白目/ハイライト消失・頬の紅潮・口開閉/フェラすぼめ・舌出し・唇チアノーゼをリアルタイム制御します（右パネルの「表情パーツ手動操作（フェラ・視線）」にも対応）。

| レイヤー／オブジェクト名 | 親階層 | 既定 Sorting Order | 役割・注意点 |
| :--- | :--- | :---: | :--- |
| `Jaw` | `FaceBase` | `20` | 顎・下顔面（口の開度に連動して下降） |
| `FaceFlushOverlay` | `FaceBase` | `21` | 頬〜顔全体の紅潮オーバーレイ（興奮・焦らし・絶頂・マスク蒸れで独立制御） |
| `EyeWhiteL` / `EyeWhiteR` | `FaceBase` | `22` | 左右の白目ベース（瞳の親） |
| `PupilL` / `PupilR` | `EyeWhiteL` / `EyeWhiteR` | `23` | 左右の黒目・瞳（カーソル視線追従・見せつけ震え・絶頂/気絶の白目寄り・瞳孔拡縮） |
| `EyeHighlightL` / `EyeHighlightR` | `PupilL` / `PupilR` | `24` | 瞳のハイライト（高窒息〜失神時に自動消失） |
| `EyelidL` / `EyelidR` | `FaceBase` | `25` | 左右の上まぶた（自動まばたき・とろん半目・見開き・失神閉眼） |
| `BrowL` / `BrowR` | `FaceBase` | `26` | 左右の眉（高さ・ハの字/しかめ角度を独立制御） |
| `MouthRoot` | `FaceBase` | `—` | 口全体の横幅・すぼめ（`-1` でフェラ/吸い付き形状）を制御する親ノード |
| `MouthInterior` | `MouthRoot` | `22` | 口腔内（開口度に連動して縦横スケール・透明度を制御） |
| `Tongue` | `MouthRoot` | `23` | 舌パーツ（Pivot `(0.5, 0.85)` 推奨・絶頂/咽せ/オーラル/手動スライダーで伸長） |
| `UpperLip` / `LowerLip` | `MouthRoot` | `24` | 上唇・下唇（開口・伸び変形に加え、高窒息時の唇チアノーゼ青紫化を適用） |

> **従来の1枚絵表情差分（10種）の併用**: `FaceBase` の差し替え用スプライトとして以下の10状態（`BDSMGame.Runtime.VFX.ExpressionState`）を `GameSystems > AdultVfxController > Expression Sprites` 配列へ登録することも可能です。

| `ExpressionState` | 表示タイミング |
| :--- | :--- |
| `Normal` | 通常・平静 |
| `Endure` | 軽い息苦しさ（`Gasping`）・鞭跡が強い時 |
| `Aroused` | 興奮上昇（`Stimulated`） |
| `Begging` | 寸止めおねだり中（`IsBegging`） |
| `AgonyGag` | 咽せ／えずき反射直後（`GagTriggeredThisStep`） |
| `Struggling` | 窒息もがき中（`Asphyxiation >= 75`） |
| `Edge` | 寸止めゾーン維持中（`EdgeZone`） |
| `Climax` | 絶頂痙攣中（`Climax`） |
| `Afterglow` | 絶頂後の余韻（`Afterglow`） |
| `Unconscious` | 酸欠気絶中（白目／半目脱力・`Unconscious`） |

### 2.4 必須アンカー＆オーバーレイ位置

各ポーズプレハブ内の以下 Transform を、差し替えたイラストの該当部位（口元・鼻孔・顎縁・手首・足首など）に合わせて配置してください。

| Transform 名 | 親階層 | 用途 |
| :--- | :--- | :--- |
| `HeadVfxAnchor` | `Head` | 頭部エフェクト基準位置 |
| `MouthAnchor` | `Head` | 口元（外部呼吸チューブ始点・粘液糸始点） |
| `NostrilAnchor` | `Head` | 鼻孔（鼻腔呼吸チューブ始点・鼻経由の粘液糸始点） |
| `ChestAnchor` | `Torso` | 胸部エフェクト・残留基準位置 |
| `CrotchAnchor` | `Crotch` | 股間エフェクト・挿入基準位置 |
| `MaskEdgeGrabAnchorL` / `MaskEdgeGrabAnchorR` | `Head` | **自由腕ポーズ時のマスク縁掴みIK目標**（マスク下縁〜頬付近に配置） |
| `IkAnchor_HandL` / `IkAnchor_HandR` | `IkAnchors` | 拘束ポーズ時の手首固定アンカー（鎖テンション演出） |
| `IkAnchor_FootL` / `IkAnchor_FootR` | `IkAnchors` | 拘束ポーズ時の足首固定アンカー |
| `SuitOverlay` / `MaskOverlay` / `OuterGearOverlay` | 任意（`Torso` や `Head` 配下） | 衣装・マスク・アウター用の `SpriteRenderer` をこの名前で配置すると `GarmentVisualController.BindRig` が自動認識し、`AdultVfxController` の肌シェーダー対象からは自動除外されます |

---

## 3. 衣装・マスクのカラー＆素材シェーダー活用法

### 3.1 白／ニュートラルグレー基調AI素材 × `BDSMGame/Garment2D` シェーダー

ラバー／Zentai／PVC／メッシュ／レザー衣装や単色マスクは、**白〜明るいニュートラルグレー（彩度0、明度70〜90%、ハイライトと皺の陰影のみ描かれた状態）** でAI生成しておくと、1枚の素材から `BDSMGame/Garment2D`（`Assets/_Project/Shaders/BDSM_Garment2D.shader`）を使ってリアルタイムに全色・全質感へ展開できます。

1. 衣装／マスク用マテリアルを作成し、Shader に `BDSMGame/Garment2D` を指定して `SuitOverlay` / `MaskOverlay` / `OuterGearOverlay` に割り当てます。
2. `GarmentVisualController` が `MaterialPropertyBlock` 経由で以下プロパティを毎フレーム自動制御します：
   - `_BaseColor`: HSVカラーピッカー・プリセット色によるリアルタイム着色（ハイライト白飛びは輝度ベースで自動保持）
   - `_Glossiness`: ラバー／PVCの鋭い光沢バンド〜Zentaiのマット質感まで連続調整
   - `_SheerAlpha` / `_WetDarken`: Zentai・メッシュの透け感と、汗・愛液・粘液（`_ResidueAmount`）による濡れ暗化＆透過強調
   - `_ClipProgress` / `_ZipperOpen`: 半脱ぎドラッグ＆胸部／股間ジッパー開閉のリアルタイム切り抜き
   - `_BulgeCenter` / `_BulgeAmp`: スーツ下装着ローターの盛り上がり＆振動歪み
   - `_XRayAlpha`: マスク内部透視プレビュー
   - `_MaskEdgeStretch`: ロック済みマスクを自由腕で引っ張った際の縁伸び変形

### 3.2 固有色素材をそのまま表示する（`UseNativeAssetColor = true`）

Kigurumi（着ぐるみ）のリアル肌色・アニメ塗りの顔、FemaleMask のリアルメイク肌色、柄物・プリント衣装など **元のAIイラストの色をそのまま出したい場合** は、`SlotColorSettings.UseNativeAssetColor = true`（シェーダープロパティ `_UseNativeColor = 1`）を使用します。

- `EquipmentStateManager.SetSlotColor(EquipSlot.HoodMask, Color.white, gloss, alpha, useNativeAssetColor: true)` を指定すると、テクスチャ本来のRGBを保ったまま光沢・濡れ暗化・透視・縁伸び効果だけを適用できます。
- 肌本体には `BDSMGame/CharacterSkin2D`（紅潮 `_BlushAmount`、顔面ほてり `_FaceFlushAmount`、顔面青ざめ `_FacePallorAmount`、唇チアノーゼ `_LipCyanosisAmount`、酸欠チアノーゼ `_CyanosisTint`、汗ツヤ `_SweatGloss`、鞭跡 `_WhipMarkAmount`、つまみ歪み `_PinchCenter`/`_PinchVector`）、粘液糸には `BDSMGame/MucusStrand2D` を割り当ててください。

---

## 4. ScriptableObject 登録手順（Unity Editor）

Project ウィンドウで右クリック → **`Create > BDSMGame > ...`** から各種データアセットを作成・差し替えできます。

### 4.1 `PoseProfileData`（`Create > BDSMGame > Pose Profile`）
- 保存先推奨: `Assets/_Project/Data/Poses/PoseProfile_<PoseName>.asset`
- 設定項目: `PoseId`, `ArmsRestrainedByPose`, `LegsRestrainedByPose`, `MasterCanvasSize (2048, 3072)`, `CameraPresets`（`Full` / `Face` / `Chest` / `Lower` のオフセットと `OrthoSize`）, `IkAnchorNormalizedPositions`（4点）。
- 新しいポーズプレハブとペアで `MainPlayScene.unity` の `GameSystems > PoseRigController > Pose Entries` に登録します。

### 4.2 `MaskItemData`（`Create > BDSMGame > Mask Item`）
全12サブタイプ（Kigurumi 3種・FemaleMask 2種・ラバー/Zentai 7種）に対応しています。差し替え時は `OverlaySprite` に生成したマスク透過PNGを指定し、以下のカテゴリ＆サブタイプを設定してください。

| カテゴリ (`MaskCategory`) | サブタイプ (`MaskSubType`) | 既定素材 | 特徴・推奨設定 |
| :--- | :--- | :--- | :--- |
| **Kigurumi (3種)** | `KigurumiRealistic` | `Latex` | リアル美少女造形・`FixedExpression = true`・`UseNativeAssetColor = true` 推奨 |
| | `KigurumiAnime` | `Latex` | アニメ調造形・`FixedExpression = true`・`UseNativeAssetColor = true` 推奨 |
| | `KigurumiMonochromeSculpt` | `PvcEnamel` | 単色彫像造形・グレー基調で任意カラー展開可 |
| **FemaleMask (2種)** | `FemaleWestern` | `Latex` | 欧米系フィメールマスク・`DefaultMouthApertureMode = Openable`・`UseNativeAssetColor = true` 推奨 |
| | `FemaleAsian` | `Latex` | アジア系フィメールマスク・`DefaultMouthApertureMode = Openable`・`UseNativeAssetColor = true` 推奨 |
| **ラバー / Zentai (7種)** | `LatexSculpted` | `Latex` | 立体顔ラバーフード（口開閉可・吸気バルブあり） |
| | `LatexSmooth` | `Latex` | のっぺらラバー（高密閉・低気流 `BaseAirflow ≈ 0.35`） |
| | `LatexOpenEyes` | `Latex` | 目出しラバー（`DefaultVisionPeephole = true`） |
| | `LatexOpenMouth` | `Latex` | 口出しラバー（`DefaultMouthApertureMode = FixedOpen`） |
| | `LatexNasalHoleOnly` | `Latex` | 鼻孔のみ開放（`HasNasalHolesOnly = true`） |
| | `LatexAirtightValve` | `Latex` | 密閉吸気バルブ付き（`HasAirValve = true`, `BaseAirflow ≈ 0.80`） |
| | `ZentaiFullHood` | `Zentai` | 全身タイツ一体フード（通気性高 `BaseAirflow ≈ 0.85`・濡れ透け大） |

### 4.3 `MaskInteriorItemData`（`Create > BDSMGame > Mask Interior Item`）
- 鼻側（`IsNasalSlot = true`）: `NasalBreathingTube`（鼻腔呼吸チューブ）, `NasalPlug`（鼻栓）
- 口側（`IsNasalSlot = false`）: `BreathingMouthpiece`（呼吸マウスピース）, `InnerDildo`（マスク内ディルド・`TriggersAutonomousGag = true`）, `BuiltInBallGag`（内蔵ボールギャグ・`TriggersAutonomousGag = true`）

### 4.4 `OutfitItemData`（`Create > BDSMGame > Outfit Item`）
- `Slot`: `BaseSuit`, `OuterGear`, `Collar`, `Eyes`, `MouthExternal`, `LimbWear`, `Restraints`
- `OverlaySprite` に衣装PNGを設定し、`CoversChest`, `CoversCrotch`, `RestrainsArms`, `RestrainsLegs`, `SensitivityBonus`, `AirflowReduction` を調整します。

### 4.5 `MaterialPreset`（`Create > BDSMGame > Material Preset`）
- 5素材（`Latex`, `Zentai`, `PvcEnamel`, `Mesh`, `Leather`）ごとの `DefaultGloss`, `DefaultSheerAlpha`, `WetDarkenFactor`, `SweatTrapMultiplier`, `SensitivityMultiplier`, `AirflowPenalty` を定義します。

### 4.6 `ToyItemData`（`Create > BDSMGame > Toy Item`）
- 5カテゴリ（`BareHand`, `HandheldVibe`, `AttachableRotor`, `Impact`, `InsertionPiston`）ごとに `IconSprite`, `BaseStimulationRate`, `IntimidationLevel`（目の前見せつけ時の震え強度）, `WhipMarkIntensity` を設定します。

---

## 5. AIボイス＆SE差し替え手順

本プロジェクトの音声エンジン（`DynamicAudioController` + `AudioRoutingLogic`）は **2層アーキテクチャ** を採用しています。

1. **第1層：口内状態による3ボイスバンク自動切替**（AI生成時に3種類の話し方で収録）
   - `Clear`（`clearVoiceBank`）: 口内装着なし（通常の喘ぎ・息遣い・おねだり）
   - `Gagged`（`gaggedVoiceBank`）: ボールギャグ・呼吸マウスピース装着時（くぐもった「んっ…んんーっ…」系）
   - `OralFilled`（`oralFilledVoiceBank`）: 口内ディルド・マスク内ディルド装着時（喉奥が詰まった「んぐっ…んぅっ…」・えずき混じり）
2. **第2層：マスク種別によるリアルタイムDSP加工**（手動で加工版WAVを作る必要なし）
   - ラバー／Zentai／FemaleMask／Kigurumi（内部反響リバーブ）のローパスフィルタ＆リバーブが `VoiceChannel` と `BreathChannel` へ自動適用されます。

### 5.1 各ボイスバンク内のイベント種別（`VoiceEventKind` 全8種）

`GameSystems > DynamicAudioController` の `Clear Voice Bank` / `Gagged Voice Bank` / `Oral Filled Voice Bank` それぞれに、複数バリエーションの `AudioClip[]` を登録するとランダム再生されます。

| `VoiceEventKind` | 再生タイミング |
| :--- | :--- |
| `IdleMoan` | 待機時の吐息・軽い声 |
| `StimulatedMoan` | 刺激・愛撫中の喘ぎ |
| `AutonomousGag` | 呼吸上昇時の自律的な咽せ・えずき |
| `Begging` | 寸止めおねだりパルス（字幕と同期） |
| `InsertionGag` | マスク内ディルド／ギャグ装着・挿入時の反射咽せ |
| `ScreamImpact` | 鞭・スパンキング被弾時の悲鳴・呻き |
| `Climax` | 絶頂時の声 |
| `RecoveryGasp` | 酸欠気絶からの蘇生時の大きな吸気・咳き込み |

### 5.2 プレースホルダー音声＆状態別バリエーションWAVファイル名一覧

最も手軽に差し替えるには、以下のWAVファイル（モノラルまたはステレオ 44.1kHz/48kHz WAV・OGG）を `Assets/_Project/Placeholders/Audio/` へ同名上書きするか、`DynamicAudioController` インスペクタの `Breath State Banks` / `Clear Voice Bank` / `Gagged Voice Bank` / `Oral Filled Voice Bank` / `Named Sfx Clips` へ直接アサインしてください。

#### 状態別マルチバリエーション呼吸・ボイスWAV（全30ファイル：連続同一再生回避対応）

`DynamicAudioController` は各状態・各ボイスバンクにつき複数バリエーション（`_0`〜`_2`、増設可）を自動読み込みし、`ClipVariationSelector` により同じクリップが連続再生されないよう切り替えながら再生します。

| ファイル名（3バリエーション） | 対応状態／バンク | 用途・収録イメージ |
| :--- | :--- | :--- |
| `breath_calm_0.wav` 〜 `breath_calm_2.wav` | `BreathAudioState.Calm`（平常） | 落ち着いた通常呼吸（ゆったりした吸気・吐気） |
| `breath_aroused_0.wav` 〜 `breath_aroused_2.wav` | `BreathAudioState.Aroused`（荒息） | 興奮上昇時の熱い荒息 |
| `breath_edge_0.wav` 〜 `breath_edge_2.wav` | `BreathAudioState.Edge`（限界） | 寸止め・絶頂間近の浅く速い喘ぎ混じり呼吸 |
| `breath_gasping_0.wav` 〜 `breath_gasping_2.wav` | `BreathAudioState.Gasping`（苦悶息） | 酸素不足・呼吸制限時の詰まった苦しい吸気 |
| `breath_struggling_0.wav` 〜 `breath_struggling_2.wav` | `BreathAudioState.Struggling`（もがき） | 高窒息時の必死の苦悶・もがき呼吸 |
| `breath_recovery_0.wav` 〜 `breath_recovery_2.wav` | `BreathAudioState.RecoveryGasp`（息継ぎ） | 失神・呼吸解放直後の大きく吸い込む息継ぎ |
| `moan_clear_0.wav` 〜 `moan_clear_2.wav` | `Clear` バンク | 口内装着なしの明瞭な喘ぎ・声（3種バリエーション） |
| `moan_gagged_0.wav` 〜 `moan_gagged_2.wav` | `Gagged` バンク | ボールギャグ／マウスピース装着時のくぐもり声（3種） |
| `moan_oral_0.wav` 〜 `moan_oral_2.wav` | `OralFilled` バンク | インナーディルド／口内充填時の喉奥詰まり声（3種） |
| `gag_cough_0.wav` 〜 `gag_cough_2.wav` | 咽せ・えずき（全バンク共通既定） | 自律嗚咽・挿入反射時の咽せ・咳き込み（3種） |

#### 互換フォールバック＆効果音WAV

| ファイル名 | チャンネル／用途 | ループ | 備考 |
| :--- | :--- | :---: | :--- |
| `breath_loop.wav` | 呼吸フォールバック（`breathLoopClip`） | あり | 状態別WAV未配置時のフォールバック |
| `moan_clear.wav` | `Clear` バンク単発フォールバック | なし | `_0..2` 未配置時のフォールバック |
| `moan_gagged.wav` | `Gagged` バンク単発フォールバック | なし | 同上 |
| `moan_oral.wav` | `OralFilled` バンク単発フォールバック | なし | 同上 |
| `gag_cough.wav` | 咽せ単発フォールバック / SFX `gag_cough` | なし | 同上 |
| `latex_rub.wav` | ラバー／PVC／レザー擦過音（`latexRubClip`） | あり | カーソル移動速度でピッチ＆音量変化 |
| `zentai_rub.wav` | Zentai／メッシュ布擦過音（`zentaiRubClip`） | あり | 同上 |
| `vibe_loop.wav` | バイブ／ローター駆動音（`vibeLoopClip`） | あり | スーツ下装着時は自動で音量を減衰 |
| `zipper.wav` | ジッパー開閉音（Named SFX: `zipper`） | なし | — |
| `wet_pull.wav` | 粘液糸・湿った着脱音（Named SFX: `wet_pull`） | なし | マスク引き剥がし時の糸切れSE |
| `whip_hit.wav` | 鞭・平手打ちヒット音（Named SFX: `whip_hit`） | なし | — |
| `chain_creak.wav` | 拘束鎖・金具きしみ音（Named SFX: `chain_creak`） | なし | — |
| `valve.wav`（任意） | 吸気バルブ開閉音（Named SFX: `valve`） | なし | 未配置時は `wet_pull.wav` にフォールバック |

> **ヒント**: ボイスやSEを差し替えた後、`BDSMGame/Generate Placeholder Assets` メニューを実行すると `Assets/_Project/Placeholders/` 配下がプレースホルダーで上書きされます。本番AIアセットは `Assets/_Project/Art/` や `Assets/_Project/Audio/` のように別フォルダへ配置してインスペクタ／ScriptableObjectから参照する運用を推奨します。
