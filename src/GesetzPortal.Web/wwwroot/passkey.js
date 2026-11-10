// Passkeys (аккаунты, D73): вход и добавление ключа через встроенный в браузер WebAuthn. Параметры выдаёт сайт
// (ASP.NET Core Identity), браузер спрашивает отпечаток / лицо / PIN, ответ уходит в обычную форму. Без поддержки
// passkeys кнопки остаются скрытыми — вход по паролю работает как обычно.
(function () {
    if (!window.PublicKeyCredential || !navigator.credentials) return;

    function fromBase64Url(value) {
        var base64 = value.replace(/-/g, '+').replace(/_/g, '/');
        while (base64.length % 4) base64 += '=';
        var binary = atob(base64), bytes = new Uint8Array(binary.length);
        for (var i = 0; i < binary.length; i++) bytes[i] = binary.charCodeAt(i);
        return bytes.buffer;
    }

    function toBase64Url(buffer) {
        var bytes = new Uint8Array(buffer), binary = '';
        for (var i = 0; i < bytes.length; i++) binary += String.fromCharCode(bytes[i]);
        return btoa(binary).replace(/\+/g, '-').replace(/\//g, '_').replace(/=+$/, '');
    }

    // Старые браузеры без parse…FromJSON / toJSON — то же вручную
    function creationOptions(json) {
        if (PublicKeyCredential.parseCreationOptionsFromJSON) return PublicKeyCredential.parseCreationOptionsFromJSON(json);
        json.challenge = fromBase64Url(json.challenge);
        json.user.id = fromBase64Url(json.user.id);
        (json.excludeCredentials || []).forEach(function (c) { c.id = fromBase64Url(c.id); });
        return json;
    }

    function requestOptions(json) {
        if (PublicKeyCredential.parseRequestOptionsFromJSON) return PublicKeyCredential.parseRequestOptionsFromJSON(json);
        json.challenge = fromBase64Url(json.challenge);
        (json.allowCredentials || []).forEach(function (c) { c.id = fromBase64Url(c.id); });
        return json;
    }

    function credentialJson(credential) {
        if (credential.toJSON) return JSON.stringify(credential);
        var response = credential.response, result = {
            id: credential.id, rawId: toBase64Url(credential.rawId), type: credential.type,
            clientExtensionResults: credential.getClientExtensionResults ? credential.getClientExtensionResults() : {},
            authenticatorAttachment: credential.authenticatorAttachment || null, response: {}
        };
        ['clientDataJSON', 'attestationObject', 'authenticatorData', 'signature', 'userHandle'].forEach(function (name) {
            if (response[name]) result.response[name] = toBase64Url(response[name]);
        });
        if (response.getTransports) result.response.transports = response.getTransports();
        return JSON.stringify(result);
    }

    document.querySelectorAll('[data-passkey]').forEach(function (form) {
        form.hidden = false;
        var unsupported = document.querySelector('[data-passkey-unsupported]');
        if (unsupported) unsupported.hidden = true;
        var button = form.querySelector('[data-passkey-start]');
        var field = form.querySelector('[data-passkey-credential]');
        var error = form.querySelector('[data-passkey-error]');
        button.addEventListener('click', async function () {
            if (error) error.hidden = true;
            button.disabled = true;
            try {
                var token = form.querySelector('input[name="__RequestVerificationToken"]').value;
                var response = await fetch(form.getAttribute('data-passkey-options'), {
                    method: 'POST', headers: { 'RequestVerificationToken': token }, credentials: 'same-origin'
                });
                if (!response.ok) throw new Error('options ' + response.status);
                var options = await response.json();
                var credential = form.getAttribute('data-passkey') === 'create'
                    ? await navigator.credentials.create({ publicKey: creationOptions(options) })
                    : await navigator.credentials.get({ publicKey: requestOptions(options) });
                field.value = credentialJson(credential);
                form.requestSubmit ? form.requestSubmit() : form.submit();
            } catch (e) {
                // Отмена в окне браузера или ошибка — сообщение, форма остаётся
                if (error) error.hidden = false;
                button.disabled = false;
            }
        });
    });
})();
