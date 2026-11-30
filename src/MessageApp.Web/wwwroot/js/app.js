$(() => {
    'use strict';

    const STATUS_ORDER = ['pending', 'failed', 'sent', 'delivered', 'read'];
    const TYPING_REPEAT_MS = 2000;
    const TYPING_EXPIRES_MS = 5000;
    const EMOJIS = [...'😀😃😄😁😆😅😂🤣😊😇🙂😉😍🥰😘😋😜🤪🤗🤔😐😏🙄😴😎🥳😢😭😤😡🤯😱🥶🤮🤒👍👎👌👏🙌🙏💪👋🤝💔💯🔥✨🎉🎂🍕🍺🚀💡✅❌'];

    const people = new Map();   // user id -> person
    const chats = new Map();    // partner id -> { messages, hasMore, loading }
    const typing = new Map();   // user id -> expiry timer
    const drafts = new Map();   // partner id -> unsent text
    let conversations = [];
    let contacts = [];
    let activeId = null;
    let view = 'chats';
    let unreadFrom = null;      // first unread message when the chat was opened
    let changes = 0;            // counts pushed events, to spot lists that went stale while loading
    let lastTypingSent = 0;

    const $app = $('#app');
    const $list = $('#list');
    const $messages = $('#messages');
    const $input = $('#message-input');

    $.ajaxSetup({ headers: { 'X-CSRF-TOKEN': $('input[name=__RequestVerificationToken]').val() } });
    $(document).on('ajaxError', (_, xhr) => { if (xhr.status === 401) location.href = '/Account/Login'; });

    const api = {
        conversations: () => $.getJSON('/api/conversations'),
        contacts: () => $.getJSON('/api/contacts'),
        messages: (id, before) => $.getJSON(`/api/conversations/${encodeURIComponent(id)}/messages`, before ? { before } : {}),
        addContact: name => $.ajax({ url: '/api/contacts', method: 'POST', contentType: 'application/json', data: JSON.stringify({ name }) }),
        removeContact: id => $.ajax({ url: `/api/contacts/${encodeURIComponent(id)}`, method: 'DELETE' }),
    };

    const connection = ChatConnection({
        onConnected() {
            $('#offline').prop('hidden', true);
            refresh();
        },
        onDisconnected() {
            $('#offline').prop('hidden', false);
        },
    });

    // ---- Small helpers -------------------------------------------------------------------

    const el = (tag, className, text) => {
        const $el = $(`<${tag}>`);
        if (className) $el.addClass(className);
        if (text !== undefined) $el.text(text);
        return $el;
    };

    const reason = error =>
        error?.responseJSON?.detail || /HubException: (.*)/.exec(error?.message ?? '')?.[1] || 'Something went wrong. Try again.';

    function toast(text) {
        const $toast = el('div', 'toast', text).appendTo('#toasts');
        setTimeout(() => $toast.remove(), 4000);
    }

    const newId = () => crypto.randomUUID?.() // only exists on https and localhost
        ?? '10000000-1000-4000-8000-100000000000'.replace(/[018]/g, c =>
            (c ^ (crypto.getRandomValues(new Uint8Array(1))[0] & (15 >> (c / 4)))).toString(16));

    function avatar(person) {
        const $avatar = el('span', 'avatar', Format.initials(person.name)).attr('aria-hidden', 'true');
        $avatar[0].style.setProperty('--hue', Format.hue(person.id));
        return $avatar.toggleClass('online', person.isOnline);
    }

    function ticks(message) {
        const check = 'M1 6l3.5 3.5L11 2.5';
        const shapes = {
            pending: 'M6 1a5 5 0 1 0 .01 0M6 3.5V6l2 1.5', failed: 'M6 1v6M6 9.5v.5',
            sent: check, delivered: `${check}M7 8.6l1 .9 6.5-7`, read: `${check}M7 8.6l1 .9 6.5-7`,
        };
        return el('span', `ticks ${message.status}`)
            .html(`<svg viewBox="0 0 16 12" width="16" height="12" aria-hidden="true"><path d="${shapes[message.status]}"/></svg>`)
            .attr({ role: 'img', 'aria-label': message.status, title: message.status });
    }

    const rank = status => STATUS_ORDER.indexOf(status);
    const isAtBottom = () => {
        const { scrollHeight, scrollTop, clientHeight } = $messages[0];
        return scrollHeight - scrollTop - clientHeight < 80;
    };
    const isWatching = () => document.visibilityState === 'visible' && document.hasFocus();
    const conversationWith = id => conversations.find(c => c.partner.id === id);

    function remember(person) {
        people.set(person.id, person);
        return person;
    }

    // ---- Sidebar -------------------------------------------------------------------------

    async function loadLists() {
        let seen;
        do {
            seen = changes;
            [conversations, contacts] = await Promise.all([api.conversations(), api.contacts()]);
        } while (seen !== changes); // something was pushed meanwhile: these lists may lack it
        contacts.forEach(remember);
        conversations.forEach(c => remember(c.partner));
        renderSidebar();
        renderHeader();
    }

    function preview(conversation) {
        const { lastMessage, partner } = conversation;
        const $preview = el('span', 'preview');
        if (typing.has(partner.id)) return $preview.addClass('is-typing').text('typing…');
        if (lastMessage.isDeleted) return $preview.addClass('deleted').text('🚫 This message was deleted');
        if (lastMessage.isMine) $preview.append(ticks(lastMessage), ' ');
        return $preview.append(document.createTextNode(lastMessage.text));
    }

    function row(person, unread) {
        return el('button', 'row')
            .attr({ type: 'button', 'data-id': person.id })
            .toggleClass('active', person.id === activeId)
            .toggleClass('unread', unread > 0)
            .append(avatar(person));
    }

    function conversationRow(c) {
        const $top = el('span', 'line').append(el('span', 'name', c.partner.name), el('time', '', Format.shortDate(c.lastMessage.sentAt)));
        const $bottom = el('span', 'line').append(preview(c));
        if (c.unreadCount > 0) {
            $bottom.append(el('span', 'badge', c.unreadCount).attr('aria-label', `${c.unreadCount} unread`));
        }
        return row(c.partner, c.unreadCount).append(el('span', 'row-body').append($top, $bottom));
    }

    function contactRow(person) {
        return row(person, 0).append(el('span', 'row-body').append(
            el('span', 'name', person.name), el('span', 'preview', presenceText(person))));
    }

    function renderSidebar() {
        const query = $('#search').val().trim().toLocaleLowerCase();
        const matches = text => text.toLocaleLowerCase().includes(query);
        const inChats = view === 'chats';

        $('#sidebar').attr('data-view', view);
        const rows = inChats
            ? conversations.filter(c => matches(c.partner.name) || matches(c.lastMessage.text)).map(conversationRow)
            : contacts.filter(p => matches(p.name)).map(contactRow);
        const empty = query ? 'Nothing found.'
            : inChats ? 'No conversations yet. Open your contacts to start one.'
            : 'No contacts yet. Add someone to start chatting.';

        // The list is rebuilt, so keep keyboard users on the row they were on.
        const focusedId = $list.find(':focus').attr('data-id');
        $list.empty().append(rows.length ? rows : el('p', 'empty', empty));
        if (focusedId) $list.find('.row').filter((_, r) => r.dataset.id === focusedId).trigger('focus');

        const unread = conversations.filter(c => c.unreadCount > 0).length;
        document.title = unread ? `(${unread}) Murmur` : 'Murmur';
    }

    function show(nextView) {
        view = nextView;
        $('#search').val('').attr('placeholder', view === 'chats' ? 'Search conversations' : 'Search contacts');
        renderSidebar();
    }

    // ---- Chat pane -----------------------------------------------------------------------

    function presenceText(person) {
        if (person.isOnline) return 'online';
        return person.lastSeenAt ? Format.lastSeen(person.lastSeenAt) : 'offline';
    }

    function renderHeader() {
        const person = people.get(activeId);
        if (!person) return;
        $('#partner-avatar').empty().append(avatar(person));
        $('#partner-name').text(person.name);
        const isTyping = typing.has(person.id);
        $('#partner-status').text(isTyping ? 'typing…' : presenceText(person)).toggleClass('is-typing', isTyping);
        $('#stranger').prop('hidden', person.isContact);
        $('#stranger-text').text(`${person.name} is not in your contacts.`);
        $('#remove-contact').prop('hidden', !person.isContact);
    }

    function bubble(message) {
        const $bubble = el('div', 'bubble').addClass(message.isMine ? 'mine' : 'theirs');
        if (message.isDeleted) {
            $bubble.append(el('span', 'text deleted', '🚫 This message was deleted'));
        } else {
            $bubble.append(el('span', 'text', message.text));
        }

        const $meta = el('span', 'meta').append(el('time', '', Format.time(message.sentAt)));
        if (message.isMine && !message.isDeleted) $meta.append(ticks(message));
        $bubble.append($meta);

        if (message.status === 'failed') {
            $bubble.append(el('button', 'retry', 'Not sent. Try again').attr('type', 'button').on('click', () => transmit(message)));
        } else if (message.isMine && message.id && !message.isDeleted) {
            $bubble.append(el('button', 'delete', '🗑').attr({ type: 'button', 'aria-label': 'Delete message', title: 'Delete for everyone' })
                .on('click', () => confirmDelete(message)));
        }
        return $bubble;
    }

    /** Scroll: 'bottom' jumps there, 'keep' preserves the view, 'follow' stays at the bottom only if already there. */
    function renderMessages(scroll = 'follow') {
        const chat = chats.get(activeId);
        if (!chat) return;
        const box = $messages[0];
        const top = box.scrollTop;
        const fromBottom = box.scrollHeight - top;
        const atBottom = isAtBottom();

        const items = [];
        let day = null;
        for (const message of chat.messages) {
            const messageDay = Format.day(message.sentAt);
            if (messageDay !== day) items.push(el('div', 'separator', day = messageDay));
            if (message.id && message.id === unreadFrom) items.push(el('div', 'separator unread-line', 'Unread messages'));
            items.push(bubble(message));
        }
        if (!items.length) items.push(el('p', 'empty', chat.loading ? 'Loading…' : 'No messages yet. Say hi!'));
        $messages.empty().append(items);

        if (scroll === 'bottom' || (scroll === 'follow' && atBottom)) {
            box.scrollTop = box.scrollHeight;
        } else if (scroll === 'keep') {
            box.scrollTop = box.scrollHeight - fromBottom; // older messages were added above
        } else {
            box.scrollTop = top;
        }
        renderJump();
    }

    function renderJump() {
        const unread = conversationWith(activeId)?.unreadCount ?? 0;
        $('#jump').prop('hidden', isAtBottom()).text(unread ? `↓ ${unread} new` : '↓');
    }

    const sameMessage = (a, b) => a.clientId === b.clientId && a.isMine === b.isMine;

    /** Adds the message or merges it into the copy already here; state only ever moves forward. */
    function upsert(chat, message) {
        const known = chat.messages.find(m => sameMessage(m, message));
        if (known) {
            const status = rank(message.status) > rank(known.status) ? message.status : known.status;
            Object.assign(known, message, { status, isDeleted: known.isDeleted || message.isDeleted });
            if (known.isDeleted) known.text = '';
        } else {
            chat.messages.push(message);
        }
        // Unsent messages have no id yet and stay at the end.
        chat.messages.sort((a, b) => (a.id && b.id ? (a.id < b.id ? -1 : 1) : (a.id ? 0 : 1) - (b.id ? 0 : 1)));
    }

    async function loadMessages(partnerId, before) {
        const chat = chats.get(partnerId);
        if (chat.loading) return;
        chat.loading = true;
        try {
            const page = await api.messages(partnerId, before);
            if (!before) {
                // Starts over from the newest page, so a gap left by a lost connection cannot remain.
                const newest = page.messages.at(-1)?.id ?? '';
                chat.messages = chat.messages.filter(m => !m.id || m.id > newest || page.messages.some(p => sameMessage(p, m)));
            }
            page.messages.forEach(m => upsert(chat, m));
            chat.hasMore = page.hasMore;
        } catch {
            toast('Could not load the messages.');
        } finally {
            chat.loading = false;
        }

        if (activeId === partnerId) {
            renderMessages(before ? 'keep' : 'bottom');
            if (!before) markRead();
        }
    }

    async function open(person) {
        if (activeId) drafts.set(activeId, $input.val());
        stopTyping();
        activeId = person.id;
        if (!people.has(person.id)) remember(person);
        if (!chats.has(person.id)) chats.set(person.id, { messages: [], hasMore: false, loading: false });

        $input.val(drafts.get(person.id) ?? '');
        fitInput();
        $('#emoji-panel').prop('hidden', true);
        $app.addClass('chat-open');
        show('chats');
        renderHeader();
        unreadFrom = null;
        const unread = conversationWith(person.id)?.unreadCount ?? 0;
        renderMessages('bottom');
        $input.trigger('focus');

        await loadMessages(person.id);
        if (!unread || activeId !== person.id) return;
        const received = chats.get(person.id).messages.filter(m => !m.isMine && m.id && !m.isDeleted);
        unreadFrom = received.at(-unread)?.id ?? null;
        renderMessages('bottom');
    }

    function close() {
        if (activeId) drafts.set(activeId, $input.val());
        stopTyping();
        activeId = null;
        $app.removeClass('chat-open');
        renderSidebar();
    }

    function markRead() {
        if (!activeId || !isWatching() || !isAtBottom() || !connection.isConnected()) return;
        const last = chats.get(activeId)?.messages.findLast(m => m.id && !m.isMine);
        const conversation = conversationWith(activeId);
        if (!last || !conversation?.unreadCount) return;
        conversation.unreadCount = 0;
        changes++;
        renderSidebar();
        connection.invoke('MarkRead', activeId, last.id).catch(() => loadLists());
    }

    async function refresh() {
        try {
            await loadLists();
            for (const id of [...chats.keys()]) {
                if (id !== activeId && !chats.get(id).messages.some(m => !m.id)) chats.delete(id);
            }
            if (activeId) await loadMessages(activeId);
            // Anything written while offline goes out now; the client id prevents duplicates.
            for (const chat of chats.values()) {
                for (const message of chat.messages.filter(m => !m.id)) await transmit(message);
            }
        } catch {
            toast('Could not refresh your conversations.');
        }
    }

    // ---- Sending -------------------------------------------------------------------------

    function send() {
        const text = $input.val().trim();
        if (!text || !activeId) return;
        const message = {
            id: null, clientId: newId(), partnerId: activeId, isMine: true, text,
            sentAt: new Date().toISOString(), status: 'pending', isDeleted: false,
        };
        upsert(chats.get(activeId), message);
        $input.val('');
        drafts.delete(activeId);
        fitInput();
        stopTyping();
        unreadFrom = null;
        renderMessages('bottom');
        transmit(message);
    }

    async function transmit(message) {
        message.status = 'pending';
        if (message.partnerId === activeId) renderMessages();
        if (!connection.isConnected()) return; // sent by refresh() after reconnecting
        try {
            const sent = await connection.invoke('SendMessage', message.partnerId, message.text, message.clientId);
            const chat = chats.get(message.partnerId);
            if (chat) upsert(chat, sent);
        } catch (error) {
            if (message.id) return; // it did arrive: the pushed copy came before the connection dropped
            if (connection.isConnected()) {
                message.status = 'failed';
                toast(reason(error));
            }
        }
        if (message.partnerId === activeId) renderMessages();
    }

    function sendTyping() {
        if (!activeId || !connection.isConnected()) return;
        if (!$input.val()) { stopTyping(); return; }
        if (Date.now() - lastTypingSent < TYPING_REPEAT_MS) return;
        lastTypingSent = Date.now();
        connection.invoke('SetTyping', activeId, true).catch(() => {});
    }

    function stopTyping() {
        if (lastTypingSent && activeId && connection.isConnected()) {
            connection.invoke('SetTyping', activeId, false).catch(() => {});
        }
        lastTypingSent = 0;
    }

    function fitInput() {
        $input.css('height', 'auto').css('height', `${Math.min($input[0].scrollHeight, 140)}px`);
    }

    // ---- Pushed events -------------------------------------------------------------------

    connection.on('MessageReceived', message => {
        changes++;
        setTyping(message.partnerId, false, message.isMine);

        const chat = chats.get(message.partnerId);
        if (chat) upsert(chat, message);

        const conversation = conversationWith(message.partnerId);
        if (!conversation) {
            // A new conversation: it can only be marked as read once the list knows it.
            loadLists().then(markRead).catch(() => {});
        } else if (message.id > conversation.lastMessage.id) {
            conversation.lastMessage = { ...message };
            if (!message.isMine) conversation.unreadCount++;
            conversations.sort((a, b) => b.lastMessage.sentAt.localeCompare(a.lastMessage.sentAt));
        }

        if (message.partnerId === activeId) {
            renderMessages();
            markRead();
        }
        renderSidebar();
    });

    connection.on('ReceiptReceived', ({ partnerId, status, upToMessageId }) => {
        changes++;
        const advance = m => {
            if (m.isMine && m.id && m.id <= upToMessageId && rank(status) > rank(m.status)) m.status = status;
        };
        chats.get(partnerId)?.messages.forEach(advance);
        const conversation = conversationWith(partnerId);
        if (conversation) advance(conversation.lastMessage);
        if (partnerId === activeId) renderMessages();
        renderSidebar();
    });

    connection.on('ConversationRead', (partnerId, upToMessageId) => {
        changes++;
        const conversation = conversationWith(partnerId);
        if (!conversation?.unreadCount) return;
        if (conversation.lastMessage.id <= upToMessageId) {
            conversation.unreadCount = 0;
            renderSidebar();
        } else {
            loadLists().catch(() => {});
        }
    });

    connection.on('MessageDeleted', message => {
        changes++;
        const stored = chats.get(message.partnerId)?.messages.find(m => m.id === message.id);
        if (stored) Object.assign(stored, { isDeleted: true, text: '' });
        if (message.partnerId === activeId) renderMessages();
        loadLists().catch(() => {}); // an unread message may have stopped counting
    });

    connection.on('PresenceChanged', ({ userId, isOnline, lastSeenAt }) => {
        changes++;
        // The same person can appear as separate objects in each list.
        [...contacts, ...conversations.map(c => c.partner), people.get(userId)]
            .filter(p => p?.id === userId)
            .forEach(p => { p.isOnline = isOnline; p.lastSeenAt = lastSeenAt ?? p.lastSeenAt; });
        if (!isOnline) setTyping(userId, false);
        renderSidebar();
        if (userId === activeId) renderHeader();
    });

    connection.on('TypingChanged', (userId, isTyping) => setTyping(userId, isTyping));

    function setTyping(userId, isTyping, isMine = false) {
        if (isMine || (!isTyping && !typing.has(userId))) return;
        clearTimeout(typing.get(userId));
        typing.delete(userId);
        // Expires on its own in case the "stopped" event never arrives.
        if (isTyping) typing.set(userId, setTimeout(() => setTyping(userId, false), TYPING_EXPIRES_MS));
        renderSidebar();
        if (userId === activeId) renderHeader();
    }

    // ---- Contacts and dialogs ------------------------------------------------------------

    async function addContact(name) {
        const person = remember(await api.addContact(name));
        await loadLists();
        return person;
    }

    $('#add-contact-form').on('submit', async event => {
        event.preventDefault();
        const $button = $(event.target).find('[type=submit]').prop('disabled', true);
        try {
            const person = await addContact($('#contact-name').val());
            $('#add-contact')[0].close();
            open(person);
        } catch (error) {
            $('#contact-error').text(reason(error));
        } finally {
            $button.prop('disabled', false);
        }
    });

    function showAddContact() {
        $('#contact-name').val('');
        $('#contact-error').text('');
        $('#add-contact')[0].showModal();
    }

    let onConfirm = null;
    function confirmAction(text, action, run) {
        onConfirm = run;
        $('#confirm-text').text(text);
        $('#confirm-ok').text(action);
        $('#confirm')[0].showModal();
    }

    $('#confirm-ok').on('click', async () => {
        $('#confirm')[0].close();
        try {
            await onConfirm();
        } catch (error) {
            toast(reason(error));
        }
    });

    $('dialog').on('click', event => { if (event.target === event.currentTarget) event.currentTarget.close(); });
    $('.dialog-cancel').on('click', event => event.target.closest('dialog').close());

    function confirmDelete(message) {
        confirmAction('Delete this message for everyone?', 'Delete', () => connection.invoke('DeleteMessage', message.id));
    }

    $('#remove-contact').on('click', () => {
        const person = people.get(activeId);
        confirmAction(`Remove ${person.name} from your contacts? Your messages are kept.`, 'Remove', async () => {
            await api.removeContact(person.id);
            person.isContact = false;
            await loadLists();
        });
    });

    $('#add-stranger').on('click', async () => {
        try {
            await addContact(people.get(activeId).name);
        } catch (error) {
            toast(reason(error));
        }
    });

    // ---- Wiring --------------------------------------------------------------------------

    $list.on('click', '.row', event => {
        const id = event.currentTarget.dataset.id;
        if (id !== activeId || view === 'contacts') open(people.get(id));
    });
    $('#show-contacts').on('click', () => show('contacts'));
    $('#show-chats').on('click', () => show('chats'));
    $('.open-add-contact').on('click', showAddContact);
    $('#search').on('input', renderSidebar);
    $('#toggle-theme').on('click', () => Theme.toggle());
    $('#back').on('click', close);

    $('#composer').on('submit', event => { event.preventDefault(); send(); });
    $input.on('input', () => { fitInput(); sendTyping(); });
    $input.on('keydown', event => {
        // isComposing: Enter is confirming an input-method suggestion, not sending.
        if (event.key === 'Enter' && !event.shiftKey && !event.originalEvent.isComposing) {
            event.preventDefault();
            send();
        }
    });

    $messages.on('scroll', () => {
        renderJump();
        markRead();
        const chat = chats.get(activeId);
        const oldest = chat?.messages.find(m => m.id);
        if (chat?.hasMore && oldest && !chat.loading && $messages[0].scrollTop < 120) loadMessages(activeId, oldest.id);
    });

    $('#jump').on('click', () => { $messages[0].scrollTop = $messages[0].scrollHeight; });

    $('#emoji-panel').append(EMOJIS.map(e => el('button', '', e).attr({ type: 'button', 'aria-label': `Insert ${e}` })));
    $('#emoji-panel').on('click', 'button', event => {
        const input = $input[0];
        input.setRangeText(event.target.textContent, input.selectionStart, input.selectionEnd, 'end');
        $input.trigger('input').trigger('focus');
    });
    $('#toggle-emoji').on('click', () => $('#emoji-panel').prop('hidden', (_, hidden) => !hidden));

    $(document).on('keydown', event => {
        if (event.key !== 'Escape' || $('dialog[open]').length) return;
        if (!$('#emoji-panel').prop('hidden')) $('#emoji-panel').prop('hidden', true);
        else if (activeId) close();
    });
    $(window).on('focus', markRead);
    $(document).on('visibilitychange', markRead);

    renderSidebar();
    connection.start();
});
