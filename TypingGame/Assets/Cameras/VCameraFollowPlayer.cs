
using UnityEngine;

[RequireComponent(typeof(Unity.Cinemachine.CinemachineVirtualCamera))]
public class VCameraFollowPlayer : MonoBehaviour
{
    public Unity.Cinemachine.CinemachineVirtualCamera Camera { get; private set; }

    private void Start()
    {
        Player.Instance.SetAsFollow(Camera);
    }

    private void Awake()
    {
        Camera = GetComponent<Unity.Cinemachine.CinemachineVirtualCamera>();
    }
}