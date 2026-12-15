using Unity.VisualScripting;
using UnityEngine;

public class PlayerDamageReceiver : MonoBehaviour
{
    [SerializeField] PlayerManager playerManager;
    [SerializeField] PlayerStatusManager playerStatusManager;
    [SerializeField] PlayerParry playerParry;
    [SerializeField] ComboManager comboManager;
    public float JustGuardTime = 0.2f; // ジャストガードの時間
    public float justguardTimer = 0f; // ジャストガードのタイマー
    public bool enableJustGuard = true; // ジャストガード(弾き)を有効にするか。リーゼロッテはfalse、ヴェルミリオンはtrue

    // パリィの判定が当たった時に再生するエフェクト(ひとまずパブリックで指定)
    public GameObject parryEffect;
    // パリィエフェクトの生成位置用オブジェクト
    public Transform parryEffectPos;

    //ダメージを受けたときのエフェクト
    public GameObject DamageEffect;

    // 2倍ダメージ回避用フラグ
    public bool isDamagedThisAttack = false;

    // チュートリアル用オブジェクト
    [SerializeField] private TutorialManager tutorialManager;

    [Header("連続ガードによる弾き受付時間の減少")]
    [SerializeField] private float guardInterval = 0.5f;
    // この時間以内に再度ガードすると連続ガード扱い

    [SerializeField] private float guardReduction = 0.06f;
    // 1回につき減少する受付時間

    [SerializeField] private float minJustGuardTime = 0.02f;
    // 最低受付時間

    [SerializeField] private float guardRecoveryTime = 0.5f;
    // この時間ガードしなければ連続回数をリセット

    private int consecutiveGuardCount = 0;
    private float lastGuardTime = -999f;

    // 現在のジャストガード受付時間
    private float CurrentJustGuardTime
    {
        get
        {
            return Mathf.Max(
                minJustGuardTime,
                JustGuardTime - consecutiveGuardCount * guardReduction
            );
        }
    }

    public void OnGuardStart()
    {
        float currentTime = Time.time;

        // 前回のガードから一定時間経過していたらリセット
        if (currentTime - lastGuardTime > guardRecoveryTime)
        {
            consecutiveGuardCount = 0;
        }
        // 短時間で再度ガードした場合
        else if (currentTime - lastGuardTime <= guardInterval)
        {
            consecutiveGuardCount++;
        }

        lastGuardTime = currentTime;

        Debug.Log("連続ガード回数：" + consecutiveGuardCount);
        Debug.Log("現在の弾き受付時間：" + CurrentJustGuardTime);
    }

    private void Update()
    {
        justguardTimer += Time.deltaTime;
    }


    private void OnTriggerEnter(Collider other)
    {
        Debug.Log("PlayerDamageReceiver: OnTriggerEnter");

        if (other.gameObject.tag == "EnemyAtk")
        {
            Debug.Log("PlayerDamageReceiver: Hit by Enemy Attack");
            EnemyController enemyController = other.gameObject.GetComponentInParent<EnemyController>();
            if (enemyController == null) return;
            // 多段ヒット防止フラグは、敵の攻撃判定だと分かってから立てる(他のトリガーで立つと本物の攻撃を無視してしまうため)
            if (isDamagedThisAttack) return;
            isDamagedThisAttack = true;
            //パリィ成功の条件
            if (playerParry.isParrying) Debug.Log("PlayerDamageReceiver: Player is Parrying");
            if (playerParry.parryState == enemyController.currentAttackDir) Debug.Log("PlayerDamageReceiver: Parry Direction Matches Attack Direction");
            if (playerParry.isParrying && playerParry.parryState == enemyController.currentAttackDir)
            {
                Debug.Log("Parry Success!");
                // ひとまずboxcolliderを無効化して攻撃を当てないようにする
                var atkCol = other.GetComponent<BoxCollider>();
                if (atkCol != null) atkCol.enabled = false;
                var atkMesh = other.GetComponent<MeshRenderer>();
                if (atkMesh != null) atkMesh.enabled = false;
                enemyController.GetParry();
                comboManager.ComboContinues();
                // パリィエフェクトの生成
                Instantiate(parryEffect, parryEffectPos.position, Quaternion.identity);
                // PlayerManagerのParryFlgをfalseにする
                playerManager.ParryFlg = false;
            }
            else
            {
                if (playerManager.UAFlg)
                {
                    return;
                }
                if (playerManager.GuardFlg)
                {
                    // PlayerGuard.Guard()の判定(<で弾く)と揃えて、ちょうど足りている場合もガード成立にする
                    if (playerStatusManager.CurrentVitality >= playerStatusManager.GuardVitalityConsumption*enemyController.GuardConsumeRate)
                    {
                        if (tutorialManager != null)
                            if (tutorialManager.tutorialNum == 1)
                                tutorialManager.TutorialCount();
                        // ジャストガードの判定
                        if (!playerManager.isLiselotte && justguardTimer <= CurrentJustGuardTime)
                        {
                            consecutiveGuardCount = 0;
                            Debug.Log("Just Guard!");
                            // 弾き: 敵の体勢を削り、弾き回数を数える(ヴェルミリオン)
                            if (playerManager.playerDeflect != null) playerManager.playerDeflect.OnDeflect(enemyController);
                            // ジャストガード成功のエフェクトを生成
                            Instantiate(parryEffect, parryEffectPos.position, Quaternion.identity);
                            // チュートリアル
                            if (tutorialManager != null)
                                if (tutorialManager.tutorialNum == 2)
                                    tutorialManager.TutorialCount();
                            comboManager.ComboContinues();
                            // パリィSE再生
                            int seIndex = Random.Range(0, 3);

                            switch (seIndex)
                            {
                                case 0:
                                    SoundManager.Instance.PlaySE("パリィ音高");
                                    break;
                                case 1:
                                    SoundManager.Instance.PlaySE("パリィ音中");
                                    break;
                                case 2:
                                    SoundManager.Instance.PlaySE("パリィ音低");
                                    break;
                            }

                            return;
                        }
                        //Debug.Log("基本=" + playerStatusManager.GuardVitalityConsumption + "レート=" + enemyController.GuardConsumeRate);
                        //Debug.Log("合算" + playerStatusManager.GuardVitalityConsumption * enemyController.GuardConsumeRate);
                        playerStatusManager.StaminaRend(playerStatusManager.GuardVitalityConsumption*enemyController.GuardConsumeRate);
                        // ガードカウンターの受付開始(リーゼロッテのみ。他キャラはplayerGuardCounterが未設定)
                        if (playerManager.playerGuardCounter != null) playerManager.playerGuardCounter.OnGuardSuccess();
                        Debug.Log(playerStatusManager.CurrentVitality);
                        return;
                    }
                    else
                    {
                        // スタミナ切れ。GuardFlgだけでなくGuard_Boxも一緒に解除する
                        playerManager.playerGuard.GuardRelease();
                        Debug.Log("Take Damage");
                        TakeDamage(enemyController.currentAttackDamage, other.transform, enemyController.currentAttackDir);
                    }
                }
                else
                {
                    Debug.Log("Take Damage");
                    TakeDamage(enemyController.currentAttackDamage, other.transform, enemyController.currentAttackDir);
                }
            }
        }
    }
    public void TakeDamage(int damage, Transform attacker, int damageDir, bool down = false)
    {
        // ダメージが0以下なら無効化
        if (damage <= 0)
        {

            return;
        }

        // 無敵中・ダウン中はダメージを受けない(PlayerManager.OnDamageと条件を揃える)
        if (playerManager.mutekiFlg || playerManager.DownFlg) return;

        // 被弾したら弾きのカウントをリセット
        if (playerManager.playerDeflect != null) playerManager.playerDeflect.ResetCount();

        // SE再生
        // ダメージSEの再生
        int seIndex = Random.Range(0, 3);

        switch (seIndex)
        {
            case 0:
                SoundManager.Instance.PlaySE("命中音血高");
                break;
            case 1:
                SoundManager.Instance.PlaySE("命中音血中");
                break;
            case 2:
                SoundManager.Instance.PlaySE("命中音血低");
                break;
        }

        // ダメージボイスの再生
        SoundManager.Instance.DamageVoice();

        // ダメージエフェクトの生成
        Instantiate(DamageEffect, transform.position + new Vector3(0, 1, 0), Quaternion.identity);

        // 攻撃中ならキャンセルし、ダメージ時のモーションを再生
        playerManager.OnDamage(damageDir, down, attacker);
        if (tutorialManager != null)
            if (!tutorialManager.isTutorialCompleted)
                return;
        playerStatusManager.HPRend(damage);
    }
}
