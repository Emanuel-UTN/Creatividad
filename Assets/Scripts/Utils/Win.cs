using UnityEngine;

public class Win : MonoBehaviour
{
    void OnTriggerExit(Collider other) { if(other.CompareTag("Player")) Coop.ExitZone(false); }
    public void OnTriggerEnter(Collider other)
    {
        if(other.CompareTag("Player"))
        {
            GameController.gameController.PlayerWin();
        }
    }
}
