using UnityEngine;

public enum SampleType
{
    Alpha,
    Beta,
    Gamma,
    Delta
}

public class BioSample : PuzzleObject
{
    private SampleType sampleType;
    public SampleType Kind => sampleType;
    private SamplePuzzle puzzle;
    public MeshRenderer sampleRenderer;

    public Material[] sampleMaterials = new Material[4];

    public void Initialize(SampleType type, SamplePuzzle puzzle)
    {
        sampleType = type;
        this.puzzle = puzzle;

        transform.position += transform.forward * 0.5f;

        sampleRenderer.material = sampleMaterials[(int)sampleType];
    }

    public override void Interact()
    {
        if (Coop.Active) CoopPuzzle.Request("sample", transform);
        else ApplyCoop();
    }

    public void ApplyCoop()
    {
        PlayerController player = PlayerController.playerController;
        if (player == null)
            return;

        Debug.Log($"Picked up sample {sampleType}");

        // Si el jugador ya tiene una muestra cargada, dejarla en el piso
        if (player.CurrentSampleType.HasValue)
        {
            SampleType oldSampleType = player.CurrentSampleType.Value;
            if (puzzle != null && puzzle.samplePrefab != null)
            {
                // Instanciar la muestra vieja un poco delante del jugador
                Vector3 dropPosition = player.transform.position + player.transform.forward * 0.8f;
                if (Coop.Active) dropPosition = transform.position;
                dropPosition.y = transform.position.y; // Mantener la altura original del suelo de la muestra

                GameObject droppedObj = Instantiate(puzzle.samplePrefab, dropPosition, Quaternion.identity, puzzle.transform);
                BioSample droppedSample = droppedObj.GetComponent<BioSample>();
                if (droppedSample != null)
                {
                    droppedSample.Initialize(oldSampleType, puzzle);
                    // Forzar posición exacta después de inicializar (evita el desplazamiento de Initialize)
                    droppedObj.transform.position = dropPosition;
                    if(Coop.Active) CoopPuzzle.Register(droppedObj.transform);
                }
            }
        }

        // Equipar la nueva muestra y hacer desaparecer esta del suelo
        player.CurrentSampleType = sampleType;
        Destroy(gameObject);
    }
}
