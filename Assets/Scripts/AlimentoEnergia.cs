using UnityEngine;

// Dato de cada alimento. MovimientoJugador recoge, cuenta y retira el objeto;
// despues pasa esta porcion a SupervivenciaJugador.Comer.
[DisallowMultipleComponent]
public class AlimentoEnergia : MonoBehaviour
{
    [SerializeField, Range(12f, 30f)] private float energia = 22f;

    public float Energia => Mathf.Clamp(energia, 12f, 30f);

    private void OnValidate()
    {
        energia = Mathf.Clamp(energia, 12f, 30f);
    }
}
