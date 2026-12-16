using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

public class SwitchingStage : MonoBehaviour
{
    [SerializeField] private string[] introduction; // ステージ紹介(両キャラ共通)
    [SerializeField] private string[] enemyName;    // 敵の名前(両キャラ共通)

    [Header("ヴェルミリオン用(任意): 紹介文・敵の名前がリーゼロッテと違うときだけ設定する(空の項目は共通のものを使う)")]
    [SerializeField] private string[] vermilionIntroduction;
    [SerializeField] private string[] vermilionEnemyName;

    [SerializeField] private TextMeshProUGUI introductionText;  // ステージ紹介用テキスト
    [SerializeField] private TextMeshProUGUI enemyNameText;     // 敵の名前用テキスト

    [SerializeField] private GameObject loadPanel;  // スライド用テキスト

    [SerializeField] private FadeController fadeController;

    [Header("移動先のシーン名(キャラごとに用意する。並びはどちらも、ボタンから渡すステージ番号の順にそろえる)")]
    [SerializeField] private string[] stageSceneNames;  // リーゼロッテ用
    [SerializeField] private string[] vermilionStageSceneNames;  // ヴェルミリオン用

    [SerializeField] private float loadTime;    // 待機時間

    [SerializeField] private SoundPush soundPush;
    public MeneManager meneManager;

    /// <summary>
    /// ボタンから番号を受け取る
    /// </summary>
    public void StageChange(int stageNo)
    {
        // 今メニューで選んでいるキャラ(ステージセレクトを開く前に決まっている)
        if (meneManager == null) Debug.LogWarning("meneManagerが未設定のため、リーゼロッテとして扱います");
        bool isVermilion = meneManager != null && meneManager.vermilionFlg;
        string[] sceneNames = isVermilion ? vermilionStageSceneNames : stageSceneNames;

        if (sceneNames == null || stageNo < 0 || stageNo >= sceneNames.Length || string.IsNullOrEmpty(sceneNames[stageNo]))
        {
            Debug.LogError((isVermilion ? "ヴェルミリオン" : "リーゼロッテ") +
                "用のステージSceneが設定されていないか、ステージ番号が不正です: " + stageNo);
            return;
        }

        // リザルトなど後のSceneで、キャラごとのハイスコアを扱えるように覚えておく
        PlayCharacter.IsVermilion = isVermilion;

        ScoreData.instance.stageNoData = stageNo;
        soundPush.DecisionPush();
        introductionText.text = PickText(isVermilion ? vermilionIntroduction : null, introduction, stageNo);
        enemyNameText.text = PickText(isVermilion ? vermilionEnemyName : null, enemyName, stageNo);

        StartCoroutine(Fade(sceneNames[stageNo]));

    }

    // キャラ専用の文字があればそれを、なければ共通の文字を返す
    private static string PickText(string[] special, string[] common, int index)
    {
        if (special != null && index < special.Length && !string.IsNullOrEmpty(special[index])) return special[index];
        return (common != null && index < common.Length) ? common[index] : "";
    }

    // 暗転開始
    private IEnumerator Fade(string stageName)
    {
        yield return StartCoroutine(fadeController.FadeInFromRight());

        // 暗転が終わったら一時停止
        yield return new WaitForSeconds(loadTime);


        AsyncOperation async = SceneManager.LoadSceneAsync(stageName);
        async.allowSceneActivation = false;

        while (async.progress < 0.9f)
        {
            yield return null;
        }

        // シーン切り替え
        async.allowSceneActivation = true;
    }
}
