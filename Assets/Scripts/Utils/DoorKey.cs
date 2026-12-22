using UnityEngine;

public class DoorKey : MonoBehaviour
{
    public float rotationSpeed = 90f; // Degrees per second
    public float amplitude = 0.1f; // Vertical movement amplitude
    public float frequency = 1f; // Vertical movement frequency
    private Vector3 initialPosition;

    void Start()
    {
        initialPosition = transform.localPosition;
        if (Coop.Active) CoopPuzzle.Register(transform);
    }

    // Update is called once per frame
    void Update()
    {
        transform.Rotate(Vector3.forward, rotationSpeed * Time.deltaTime);
        transform.localPosition = initialPosition + Vector3.up * Mathf.Sin(Time.time * frequency) * amplitude;
    }

    public void Collect()
    {
        PlayerController.playerController.KeyCount++;
        Destroy(gameObject);
    }

    public void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player"))
        {
            if (Coop.Active) { CoopPuzzle.Request("key", transform); return; }
            Collect();
        }
    }
}
