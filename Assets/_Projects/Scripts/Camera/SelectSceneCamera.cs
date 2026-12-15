using UnityEngine;

public class SelectSceneCamera : MonoBehaviour
{
    public Transform LiselotteCameraPoint;       // リーゼロッテのカメラポジション
    public Transform VermilionCameraPoint;      // ヴェルミリオンのカメラポジション

    public MeneManager meneManager;

    public float moveSpeed = 5f;
    public float rotateSpeed = 5f;

    private Transform targetPoint;

    private void Start()
    {

        if (WeaponInventory.Instance.V_Flg)
        {
            SetVermilion();
        }
        else
        {
            SetLiselotte();
        }
    }

    private void Update()
    {
        // なめらかに移動
        transform.position = Vector3.Lerp(
            transform.position,
            targetPoint.position,
            moveSpeed * Time.deltaTime
        );

        // なめらかに回転
        transform.rotation = Quaternion.Slerp(
            transform.rotation,
            targetPoint.rotation,
            rotateSpeed * Time.deltaTime
        );
    }

    // =========================
    // LRとかで呼び出す
    // =========================

    public void SetLiselotte()
    {
        if (meneManager._panelFlg)
        {
            meneManager.vermilionFlg = false;
            targetPoint = LiselotteCameraPoint;
            WeaponInventory.Instance.V_Flg = false;
        }
    }

    public void SetVermilion()
    {
        if (meneManager._panelFlg)
        {
            meneManager.vermilionFlg = true;
            targetPoint = VermilionCameraPoint;
            WeaponInventory.Instance.V_Flg = true;
        }
    }
}