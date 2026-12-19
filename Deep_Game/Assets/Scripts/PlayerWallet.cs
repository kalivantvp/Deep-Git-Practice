using System;
using UnityEngine;

/// <summary>
/// Деньги игрока. Вешается на лодку/игрока.
/// OnMoneyChanged пригодится позже для UI и системы прокачки.
/// </summary>
public class PlayerWallet : MonoBehaviour
{
    [SerializeField] private int money;

    public int Money => money;

    /// <summary>Вызывается при любом изменении баланса. Аргумент — новый баланс.</summary>
    public event Action<int> OnMoneyChanged;

    public void Add(int amount)
    {
        money += amount;
        OnMoneyChanged?.Invoke(money);
        Debug.Log($"[Wallet] +{amount}  ->  {money}");
    }

    /// <summary>Пытается списать сумму. Возвращает false, если денег не хватает.</summary>
    public bool TrySpend(int amount)
    {
        if (amount > money)
            return false;

        money -= amount;
        OnMoneyChanged?.Invoke(money);
        return true;
    }
}
