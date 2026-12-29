using UnityEngine;

namespace Services
{
    public abstract class MonoRegistrable : MonoBehaviour, IRegistrable
    {
        protected void Reset()
        {
            name = GetType().Name;
        }

        // The locator is static and outlives the scene: without this, reloading the scene fails.
        protected virtual void OnDestroy()
        {
            ServiceLocator.Unregister(this);
        }
    }
}
