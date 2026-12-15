using System.Collections;
using UnityEngine;

public class PlayerMeleeCombo : MonoBehaviour
{
    public PlayerManager playerManager;

    private bool attackButtonPressedThisFrame;
    private bool bufferedCombo;

    private int comboStep = 0;
    private float comboTimer = 0f;

    public float comboResetTime;
    public float[] animTimes;
    public float[] comboColOffset;

    public bool isFirstAttack = true;
    public bool isLastAttack = true;

    private bool seFlg = false;
    private int activeHitWindow = -1;
    private bool firstcheck = false;
    private Coroutine currentCoroutine;

    public HitTiming[] comboHitData;

    [Header("攻撃判定の設定")]
    [Tooltip("従来の判定持続時間。アニメーション時間基準です。")]
    [SerializeField] private float ColResetTime = 0.05f;

    [Tooltip("各ヒットの最低持続時間（実時間）。次のヒットとの間隔が短い場合は自動で短縮します。")]
    [SerializeField] private float minHitDuration = 0.08f;

    [Tooltip("連続する攻撃判定の間に確保したいOFF時間（実時間）。")]
    [SerializeField] private float minHitOffDuration = 0.02f;

    public PlayerStatusManager playerStatusManager;

    [Min(0.01f)]
    public float attackSpeed = 1f;

    private void FirstCheck()
    {
        int len = playerManager.comboAnims.Length;

        if (animTimes == null || comboHitData == null ||
            comboColOffset == null ||
            animTimes.Length != len ||
            comboHitData.Length != len ||
            comboColOffset.Length != len)
        {
            Debug.LogError(
                $"コンボ配列の長さが一致していません。 " +
                $"Anim:{(animTimes == null ? 0 : animTimes.Length)}, " +
                $"HitData:{(comboHitData == null ? 0 : comboHitData.Length)}, " +
                $"ColOffset:{(comboColOffset == null ? 0 : comboColOffset.Length)}, " +
                $"Animations:{len}"
            );
        }

        firstcheck = true;
    }

    public void MeleeCombo()
    {
        if (!firstcheck)
            FirstCheck();

        if (comboStep != animTimes.Length - 1)
            attackButtonPressedThisFrame = true;

        if (attackButtonPressedThisFrame && !playerManager.ComboFlg)
        {
            attackButtonPressedThisFrame = false;
            currentCoroutine = StartCoroutine(ComboAttack());
        }
    }

    private IEnumerator ComboAttack()
    {
        if (comboStep >= comboHitData.Length)
            yield break;

        if (playerManager.dummyFlg)
            yield break;

        playerManager.ComboFlg = true;

        // この攻撃に適用するバフを確定
        playerStatusManager.BeginAttack();

        float currentAttackSpeed = Mathf.Max(0.01f, attackSpeed);
        playerManager.anim.speed = currentAttackSpeed;

        bufferedCombo = false;

        playerManager.ContinuousPlayAnim(
            playerManager.comboAnims[comboStep],
            0.05f
        );

        playerManager.faceController.PlayCustomExpression(
            "attack",
            animTimes[comboStep]
        );

        comboTimer = 0f;
        seFlg = false;

        isFirstAttack = true;
        isLastAttack = (comboStep == playerManager.comboAnims.Length - 1);

        playerStatusManager.MeleeAtkOnOff(true);

        if (playerStatusManager.nowAtkState != "MeleeComboFinish")
            playerStatusManager.nowAtkState = "MeleeCombo";

        activeHitWindow = -1;

        float[] hitList = comboHitData[comboStep].hitTimes;

        if (hitList == null)
            hitList = new float[0];

        // hitTimesを時間順に設定しておくこと。
        // 各ヒットの判定時間は、次のヒットまでの間隔を超えないようにする。
        while (comboTimer < animTimes[comboStep])
        {
            float previousComboTimer = comboTimer;
            comboTimer += Time.deltaTime * currentAttackSpeed;

            int currentHitWindow = -1;
            bool crossedWholeWindow = false;
            int crossedWindowCount = 0;

            for (int i = 0; i < hitList.Length; i++)
            {
                float start = hitList[i];

                if (start < 0f)
                    continue;

                // 実時間で最低持続時間を確保しつつ、
                // 次のヒットより前に必ずOFF時間を作る。
                float duration = Mathf.Max(
                    ColResetTime,
                    minHitDuration * currentAttackSpeed
                );

                if (i + 1 < hitList.Length)
                {
                    float gap = hitList[i + 1] - start;
                    float requiredOffGap = minHitOffDuration * currentAttackSpeed;

                    if (gap <= requiredOffGap)
                    {
                        // 1フレーム以上のOFF時間を作れないほど間隔が短い。
                        // この場合、別々のCollider接触として検出する保証はできない。
                        duration = Mathf.Max(0f, gap - requiredOffGap);
                    }
                    else
                    {
                        duration = Mathf.Min(duration, gap - requiredOffGap);
                    }
                }

                float end = start + duration;

                bool isInsideWindow =
                    comboTimer >= start &&
                    comboTimer < end;

                bool crossedWindowThisFrame =
                    previousComboTimer < start &&
                    comboTimer >= start;

                bool skippedEntireWindow =
                    previousComboTimer < start &&
                    comboTimer >= end;

                if (isInsideWindow)
                {
                    currentHitWindow = i;
                }
                else if (skippedEntireWindow)
                {
                    // フレーム間で短い判定時間を飛び越えた場合、
                    // そのフレームだけONにする。
                    crossedWholeWindow = true;
                    crossedWindowCount++;
                    currentHitWindow = i;
                }
                else if (crossedWindowThisFrame)
                {
                    crossedWindowCount++;
                }
            }

            bool hitActive = currentHitWindow >= 0;

            // 判定が切り替わったときにSEを再生する。
            if (currentHitWindow != activeHitWindow && hitActive)
            {
                Debug.Log(
                    $"Combo {comboStep + 1}: Hit {currentHitWindow + 1}"
                );

                if (comboStep != 0)
                    isFirstAttack = false;

                int seIndex = Random.Range(0, 3);

                switch (seIndex)
                {
                    case 0:
                        SoundManager.Instance.PlaySE("攻撃音高");
                        break;
                    case 1:
                        SoundManager.Instance.PlaySE("攻撃音中");
                        break;
                    case 2:
                        SoundManager.Instance.PlaySE("攻撃音低");
                        break;
                }
            }

            if (crossedWindowCount > 1)
            {
                Debug.LogWarning(
                    "同じフレーム内に複数の攻撃判定タイミングを通過しました。" +
                    "攻撃間隔が短すぎる可能性があります。"
                );
            }

            // 各hitTimesの時間帯ごとにColliderをON/OFFする。
            // 次のヒットまでの間にOFF時間が入るよう、上で持続時間を調整している。
            playerStatusManager.GB_AtkOnOff(hitActive);

            activeHitWindow = hitActive ? currentHitWindow : -1;

            // 次のコンボ入力を予約
            if (attackButtonPressedThisFrame)
            {
                bufferedCombo = true;
                attackButtonPressedThisFrame = false;
            }

            yield return null;
        }

        // 攻撃アニメーション終了時
        playerStatusManager.MeleeAtkOnOff(false);
        playerStatusManager.GB_AtkOnOff(false);
        activeHitWindow = -1;

        if (bufferedCombo)
        {
            comboStep = (comboStep + 1) % playerManager.comboAnims.Length;

            if (comboStep == playerManager.comboAnims.Length - 1)
                playerStatusManager.nowAtkState = "MeleeComboFinish";

            currentCoroutine = StartCoroutine(ComboAttack());
        }
        else
        {
            ResetComboState();
        }
    }

    private void ResetComboState()
    {
        comboStep = 0;
        playerManager.ComboFlg = false;
        playerStatusManager.nowAtkState = "";
        playerManager.anim.speed = 1f;

        playerStatusManager.MeleeAtkOnOff(false);
        playerStatusManager.GB_AtkOnOff(false);

        activeHitWindow = -1;
        attackButtonPressedThisFrame = false;
        bufferedCombo = false;
    }

    public void Stop()
    {
        if (currentCoroutine != null)
        {
            StopCoroutine(currentCoroutine);
            currentCoroutine = null;
        }

        playerManager.anim.speed = 1f;
        playerManager.PlayAnim(playerManager.aNameIdol);

        comboStep = 0;
        attackButtonPressedThisFrame = false;
        bufferedCombo = false;
        playerManager.ComboFlg = false;

        playerStatusManager.MeleeAtkOnOff(false);
        playerStatusManager.GB_AtkOnOff(false);

        activeHitWindow = -1;
        playerStatusManager.nowAtkState = "";
        seFlg = false;
    }
}
