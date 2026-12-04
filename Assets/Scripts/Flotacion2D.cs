using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(SpriteRenderer))]
public class Flotacion2D : MonoBehaviour
{
    [SerializeField, Min(0f)] private float amplitud = 0.08f;
    [SerializeField, Min(0.01f)] private float frecuencia = 1f;
    [SerializeField, Range(0f, 15f)] private float anguloGiro = 4f;
    // Fase en radianes para que distintos alimentos no floten todos a la vez.
    [SerializeField] private float faseInicial = 0f;

    private Vector3 posicionInicial;
    private Quaternion rotacionInicial;
    private bool preparado;

    // Este componente se coloca en el hijo visual; el collider queda en su padre.
    private void Awake()
    {
        posicionInicial = transform.localPosition;
        rotacionInicial = transform.localRotation;
        preparado = true;
    }

    private void Update()
    {
        float onda = Mathf.Sin(Time.timeSinceLevelLoad * frecuencia * 2f * Mathf.PI + faseInicial);
        transform.localPosition = posicionInicial + Vector3.up * (onda * amplitud);
        transform.localRotation = rotacionInicial * Quaternion.Euler(0f, 0f, onda * anguloGiro);
    }

    private void OnDisable()
    {
        if (!preparado)
        {
            return;
        }

        transform.localPosition = posicionInicial;
        transform.localRotation = rotacionInicial;
    }

    private void OnValidate()
    {
        amplitud = Mathf.Max(0f, amplitud);
        frecuencia = Mathf.Max(0.01f, frecuencia);
        anguloGiro = Mathf.Clamp(anguloGiro, 0f, 15f);
    }
}
