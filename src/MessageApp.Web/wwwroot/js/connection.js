// The socket: keeps itself connected and reports its state.
window.ChatConnection = (() => {
    'use strict';
    const RETRY_MS = 3000;

    return function create({ onConnected, onDisconnected }) {
        const hub = new signalR.HubConnectionBuilder()
            .withUrl('/hubs/chat')
            .withAutomaticReconnect({ nextRetryDelayInMilliseconds: ({ previousRetryCount }) => (previousRetryCount === 0 ? 0 : RETRY_MS) })
            .configureLogging(signalR.LogLevel.Error)
            .build();

        async function start() {
            try {
                await hub.start();
                onConnected();
            } catch (error) {
                if (error.statusCode === 401) {
                    location.href = '/Account/Login';
                    return;
                }
                onDisconnected();
                setTimeout(start, RETRY_MS);
            }
        }

        hub.onreconnecting(onDisconnected);
        hub.onreconnected(onConnected);
        hub.onclose(() => { onDisconnected(); setTimeout(start, RETRY_MS); });

        return {
            start,
            on: (event, handler) => hub.on(event, handler),
            invoke: (method, ...args) => hub.invoke(method, ...args),
            isConnected: () => hub.state === signalR.HubConnectionState.Connected,
        };
    };
})();
