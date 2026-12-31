// SPDX-License-Identifier: MIT
// Copyright (c) 2026 Raton team (raton.fun)
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Sillet.Core;

namespace Sillet.Chains.Utxo
{
    public sealed class FallbackProvider : IUtxoProvider
    {
        private readonly IUtxoProvider primary;
        private readonly IUtxoProvider backup;

        public FallbackProvider(IUtxoProvider primary, IUtxoProvider backup)
        {
            this.primary = primary;
            this.backup = backup;
        }

        private async Task<T> Ask<T>(Func<IUtxoProvider, Task<T>> call, Func<T, bool> isEmpty)
        {
            T first = default(T);
            var gotFirst = false;
            try
            {
                first = await call(primary).ConfigureAwait(false);
                gotFirst = true;
                if (!isEmpty(first)) return first;
            }
            catch (Exception ex) when (!(ex is OperationCanceledException))
            {
            }
            try
            {
                var second = await call(backup).ConfigureAwait(false);
                if (gotFirst && isEmpty(second)) return first;
                return second;
            }
            catch (Exception) when (gotFirst)
            {
                return first;
            }
        }

        public Task<IList<Utxo>> GetUtxosAsync(string address, CancellationToken ct)
        {
            return Ask(p => p.GetUtxosAsync(address, ct), list => list == null || list.Count == 0);
        }

        public Task<long> GetBalanceAsync(string address, CancellationToken ct)
        {
            return Ask(p => p.GetBalanceAsync(address, ct), value => value <= 0);
        }

        public Task<IList<ProviderTx>> GetRecentTxsAsync(string address, CancellationToken ct)
        {
            return Ask(p => p.GetRecentTxsAsync(address, ct), list => list == null || list.Count == 0);
        }

        public Task<AddressInfo> GetAddressInfoAsync(string address, CancellationToken ct)
        {
            return Ask(p => p.GetAddressInfoAsync(address, ct), info => info == null || (info.Balance == 0 && info.TxCount == 0));
        }

        public Task<decimal> GetFeeRateAsync(FeeSpeed speed, CancellationToken ct)
        {
            return Ask(p => p.GetFeeRateAsync(speed, ct), rate => rate <= 0);
        }

        public Task<int> GetConfirmationsAsync(string txId, CancellationToken ct)
        {
            return Ask(p => p.GetConfirmationsAsync(txId, ct), count => count <= 0);
        }

        public Task<TxDetail> GetTxDetailAsync(string txId, CancellationToken ct)
        {
            return Ask(p => p.GetTxDetailAsync(txId, ct), detail => detail == null);
        }

        public Task<string> GetRawTxAsync(string txId, CancellationToken ct)
        {
            return Ask(p => p.GetRawTxAsync(txId, ct), raw => string.IsNullOrEmpty(raw));
        }

        public async Task<string> BroadcastAsync(string rawHex, CancellationToken ct)
        {
            try
            {
                return await primary.BroadcastAsync(rawHex, ct).ConfigureAwait(false);
            }
            catch (Exception ex) when (!(ex is OperationCanceledException))
            {
                try
                {
                    return await backup.BroadcastAsync(rawHex, ct).ConfigureAwait(false);
                }
                catch (Exception)
                {
                    throw ex;
                }
            }
        }
    }
}
