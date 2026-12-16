using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// ステージセレクトパネルに付ける。解放済みのステージのボタンだけを表示する。
/// ステージの解放は両キャラ共通なので、リーゼロッテ用・ヴェルミリオン用のパネルそれぞれに付けて使う。
/// ステージが増えたときは、ステージ1から順に並べたボタンを、stageButtonsへ追加するだけでよい。
/// </summary>
public class StageSelectRe : MonoBehaviour
{
    [SerializeField] private Button[] stageButtons; // ステージボタン(ステージ1から順に並べる。i番目がステージ(i+1))

    // パネルを開くたびに更新する(Sceneを開いた直後だけでなく、開き直したときの解放状況にも合わせる)
    private void OnEnable()
    {
        Refresh();
    }

    /// <summary>
    /// 解放状況に合わせて、ボタンの表示を更新する
    /// </summary>
    public void Refresh()
    {
        StageClearCheck.Init();

        for (int i = 0; i < stageButtons.Length; i++)
        {
            if (stageButtons[i] == null) continue;

            int stageNo = i + 1;
            bool unlocked = StageClearCheck.IsStageUnlocked(stageNo);

            // 解放しているステージのみ表示
            stageButtons[i].gameObject.SetActive(unlocked);
        }
    }
}
