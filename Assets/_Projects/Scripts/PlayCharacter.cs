/// <summary>
/// 今プレイしているキャラと、キャラごとのハイスコアの保存キー。
/// ステージ選択(SwitchingStage)で設定され、リザルトなど後のSceneから参照される(static なのでScene移動後も残る)。
/// </summary>
public static class PlayCharacter
{
    /// <summary>
    /// ヴェルミリオンをプレイしているならtrue(リーゼロッテはfalse)
    /// </summary>
    public static bool IsVermilion;

    /// <summary>
    /// ハイスコアの保存キー。
    /// リーゼロッテは今までと同じキーなので、これまでのセーブデータがそのまま使える。ヴェルミリオンは別のキーになる。
    /// ステージ番号をキーに含めるだけなので、ステージが増えてもそのまま使える。
    /// </summary>
    public static string HighScoreKey(int stageNo, bool isVermilion)
    {
        return (isVermilion ? "HigeScoreV" : "HigeScore") + stageNo;
    }

    /// <summary>
    /// 今プレイしているキャラのハイスコアの保存キー
    /// </summary>
    public static string HighScoreKey(int stageNo)
    {
        return HighScoreKey(stageNo, IsVermilion);
    }
}
