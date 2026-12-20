const $ = (selector) => document.querySelector(selector);

// Dane z API trafiają do HTML w kilku miejscach. Escapowanie chroni
// przed potraktowaniem ich jako kodu HTML.
function escapeHtml(value) {
    return String(value ?? '').replace(/[&<>"']/g, (character) => {
        const replacements = {
            '&': '&amp;',
            '<': '&lt;',
            '>': '&gt;',
            '"': '&quot;',
            "'": '&#39;'
        };

        return replacements[character];
    });
}

const statusLabels = {
    Queued: 'W kolejce',
    Running: 'W trakcie',
    Completed: 'Ukończone',
    Aborted: 'Przerwane',
    Cancelled: 'Anulowane',
    Pending: 'Oczekuje',
    Assigned: 'Przydzielone',
    Idle: 'Wolny',
    Busy: 'Zajęty',
    Dead: 'Martwy',
    User: 'Użytkownik',
    Admin: 'Administrator'
};

function createStatusBadge(status) {
    const label = statusLabels[status] || status;

    return `
    <span class="status-badge ${escapeHtml(status)}">
      ${escapeHtml(label)}
    </span>
  `;
}

function formatDate(date) {
    return date ? new Date(date).toLocaleString('pl-PL') : '–';
}

function isJobFinished(status) {
    return ['Completed', 'Cancelled', 'Aborted'].includes(status);
}

let currentUser = null;
let activeTab = null;
let selectedJobId = null;
let passwordTargetUserId = null;
let errorTimeout = null;
let isRefreshing = false;

function showError(message) {
    const errorElement = $('#errorMessage');

    errorElement.textContent = message;
    errorElement.hidden = false;

    clearTimeout(errorTimeout);
    errorTimeout = setTimeout(() => {
        errorElement.hidden = true;
    }, 5000);
}

async function apiRequest(method, url, body) {
    let response;

    try {
        response = await fetch('/api' + url, {
            method,
            headers: body !== undefined
                ? { 'Content-Type': 'application/json' }
                : {},
            body: body !== undefined ? JSON.stringify(body) : undefined
        });
    } catch {
        throw new Error('Brak połączenia z serwerem.');
    }

    if (response.status === 401 && url !== '/auth/login') {
        currentUser = null;
        showLoginScreen();
        throw new Error('Sesja wygasła – zaloguj się ponownie.');
    }

    if (response.status === 204 || response.status === 202) {
        return null;
    }

    const responseData = await response.json().catch(() => null);

    if (!response.ok) {
        throw new Error(
            responseData?.error || `Błąd serwera (${response.status}).`
        );
    }

    return responseData;
}

async function performAction(action) {
    try {
        await action();
        await refreshCurrentTab();
    } catch (error) {
        showError(error.message);
    }
}

function showLoginScreen() {
    $('#app').hidden = true;
    $('#login').hidden = false;
}

function setupApplication() {
    $('#login').hidden = true;
    $('#app').hidden = false;

    $('#currentUser').textContent =
        `${currentUser.username} (${statusLabels[currentUser.role]})`;

    const availableTabs = currentUser.role === 'Admin'
        ? [
            ['overview', 'Przegląd'],
            ['jobs', 'Zadania'],
            ['nodes', 'Węzły'],
            ['users', 'Użytkownicy']
        ]
        : [
            ['jobs', 'Moje zadania']
        ];

    $('#tabs').innerHTML = availableTabs
        .map(([key, title]) => `<button type="button" data-tab="${key}">${title}</button>`)
        .join('');

    selectedJobId = null;
    selectTab(availableTabs[0][0]);
}

function selectTab(tabName) {
    activeTab = tabName;

    document.querySelectorAll('#tabs button').forEach((button) => {
        button.classList.toggle('active', button.dataset.tab === tabName);
    });

    document.querySelectorAll('main > div').forEach((section) => {
        section.hidden = section.id !== `tab-${tabName}`;
    });

    refreshCurrentTab();
}

async function refreshCurrentTab() {
    if (isRefreshing || !currentUser) {
        return;
    }

    isRefreshing = true;

    try {
        switch (activeTab) {
            case 'overview':
                await loadOverview();
                break;

            case 'jobs':
                await loadJobs();
                break;

            case 'nodes':
                await loadNodes();
                break;

            case 'users':
                await loadUsers();
                break;
        }
    } catch (error) {
        if (currentUser) {
            showError(error.message);
        }
    } finally {
        isRefreshing = false;
    }
}

async function loadOverview() {
    const statistics = await apiRequest('GET', '/admin/stats');

    const items = [
        ['Węzły wolne', statistics.nodesIdle],
        ['Węzły zajęte', statistics.nodesBusy],
        ['Węzły martwe', statistics.nodesDead],
        ['Zadania w kolejce', statistics.jobsQueued],
        ['Zadania w trakcie', statistics.jobsRunning],
        ['Zadania ukończone', statistics.jobsCompleted],
        ['Zadania przerwane', statistics.jobsAborted],
        ['Zadania anulowane', statistics.jobsCancelled],
        ['Podzadania oczekujące', statistics.subTasksPending],
        ['Podzadania przydzielone', statistics.subTasksAssigned],
        ['Podzadania ukończone', statistics.subTasksCompleted]
    ];

    $('#statistics').innerHTML = items.map(([label, value]) => `
    <div class="statistic">
      <strong>${value}</strong>
      ${label}
    </div>
  `).join('');
}

async function loadJobs() {
    const isAdmin = currentUser.role === 'Admin';

    $('#jobsTitle').textContent = isAdmin
        ? 'Wszystkie zadania'
        : 'Moje zadania';

    $('#jobsHead').innerHTML = `
    <tr>
      <th>Id</th>
      ${isAdmin ? '<th>Właściciel</th>' : ''}
      <th>Status</th>
      <th>Priorytet</th>
      <th>Klatki</th>
      <th>Węzły</th>
      <th>Postęp</th>
      <th>Utworzono</th>
      <th></th>
    </tr>
  `;

    const jobs = await apiRequest(
        'GET',
        '/jobs' + (isAdmin ? '?all=true' : '')
    );

    $('#jobsBody').innerHTML = jobs.map((job) => `
    <tr class="${job.id === selectedJobId ? 'selected' : ''}">
      <td>#${job.id}</td>
      ${isAdmin ? `<td>${escapeHtml(job.ownerName)}</td>` : ''}
      <td>${createStatusBadge(job.status)}</td>
      <td>${job.priority}</td>
      <td>${job.frameCount} × ${job.frameTime}</td>
      <td>${job.requestedNodes}</td>
      <td>
        <progress max="100" value="${job.progress}"></progress>
        ${Math.round(job.progress)}%
      </td>
      <td>${formatDate(job.createdAt)}</td>
      <td class="text-right">
        <button type="button" data-action="job-details" data-id="${job.id}">
          Szczegóły
        </button>

        ${isJobFinished(job.status)
            ? `<button type="button" data-action="job-delete" data-id="${job.id}">Usuń</button>`
            : `<button type="button" data-action="job-cancel" data-id="${job.id}">Anuluj</button>`
        }
      </td>
    </tr>
  `).join('') || `
    <tr>
      <td colspan="9" class="muted">Brak zadań.</td>
    </tr>
  `;

    if (selectedJobId !== null) {
        await loadJobDetails();
    }
}

async function loadJobDetails() {
    try {
        const details = await apiRequest('GET', '/jobs/' + selectedJobId);

        $('#jobDetails').hidden = false;
        $('#jobDetailsTitle').textContent =
            `Zadanie #${details.job.id} – podzadania`;

        $('#subTasksBody').innerHTML = details.subTasks.map((subTask) => `
      <tr>
        <td>#${subTask.id}</td>
        <td>${subTask.firstFrame}–${subTask.lastFrame}</td>
        <td>${createStatusBadge(subTask.status)}</td>
        <td>
          <progress max="100" value="${subTask.progress}"></progress>
          ${Math.round(subTask.progress)}%
        </td>
        <td>${subTask.assignedNodeId ?? '–'}</td>
        <td>${subTask.attempts}</td>
        <td>${escapeHtml(subTask.result ?? '')}</td>
      </tr>
    `).join('');
    } catch {
        selectedJobId = null;
        $('#jobDetails').hidden = true;
    }
}

async function loadNodes() {
    const nodes = await apiRequest('GET', '/admin/nodes');

    $('#nodesBody').innerHTML = nodes.map((node) => `
    <tr>
      <td>#${node.id}</td>
      <td>${createStatusBadge(node.state)}</td>
      <td>${node.power}</td>
      <td>${node.jobId ? '#' + node.jobId : '–'}</td>
      <td>${node.subTaskId ? '#' + node.subTaskId : '–'}</td>
      <td>${formatDate(node.lastSeen)}</td>
      <td class="text-right">
        <button type="button" data-action="node-freeze" data-id="${node.id}">Zamroź</button>
        <button type="button" data-action="node-unfreeze" data-id="${node.id}">Odmroź</button>
        <button type="button" data-action="node-kill" data-id="${node.id}">Zabij</button>
        <button type="button" data-action="node-close" data-id="${node.id}">Zamknij</button>

        ${node.state === 'Dead'
            ? `<button type="button" data-action="node-delete" data-id="${node.id}">Usuń</button>`
            : ''
        }
      </td>
    </tr>
  `).join('') || `
    <tr>
      <td colspan="7" class="muted">Brak węzłów – dodaj je powyżej.</td>
    </tr>
  `;
}

async function loadUsers() {
    const users = await apiRequest('GET', '/admin/users');

    $('#usersBody').innerHTML = users.map((user) => `
    <tr>
      <td>#${user.id}</td>
      <td>${escapeHtml(user.username)}</td>
      <td>
        <select data-action="user-role" data-id="${user.id}">
          ${['User', 'Admin'].map((role) => `
            <option value="${role}" ${role === user.role ? 'selected' : ''}>
              ${statusLabels[role]}
            </option>
          `).join('')}
        </select>
      </td>
      <td>${user.jobCount}</td>
      <td class="text-right">
        <button
          type="button"
          data-action="user-password"
          data-id="${user.id}"
          data-name="${escapeHtml(user.username)}"
        >
          Ustaw hasło
        </button>

        <button type="button" data-action="user-delete" data-id="${user.id}">
          Usuń
        </button>
      </td>
    </tr>
  `).join('');
}

$('#loginForm').addEventListener('submit', async (event) => {
    event.preventDefault();

    const formData = new FormData(event.target);

    try {
        currentUser = await apiRequest('POST', '/auth/login', {
            username: formData.get('username'),
            password: formData.get('password')
        });

        event.target.reset();
        setupApplication();
    } catch (error) {
        showError(error.message);
    }
});

$('#logoutButton').addEventListener('click', async () => {
    await apiRequest('POST', '/auth/logout').catch(() => { });
    currentUser = null;
    showLoginScreen();
});

$('#tabs').addEventListener('click', (event) => {
    const tabButton = event.target.closest('button[data-tab]');

    if (tabButton) {
        selectTab(tabButton.dataset.tab);
    }
});

$('#jobForm').addEventListener('submit', (event) => {
    event.preventDefault();

    const formData = new FormData(event.target);

    performAction(() => apiRequest('POST', '/jobs', {
        frameCount: Number(formData.get('frameCount')),
        frameTime: Number(formData.get('frameTime')),
        priority: Number(formData.get('priority')),
        requestedNodes: Number(formData.get('requestedNodes'))
    }));
});

$('#nodeForm').addEventListener('submit', (event) => {
    event.preventDefault();

    const formData = new FormData(event.target);

    performAction(() => apiRequest('POST', '/admin/nodes', {
        count: Number(formData.get('count')),
        power: Number(formData.get('power'))
    }));
});

$('#userForm').addEventListener('submit', (event) => {
    event.preventDefault();

    const formData = new FormData(event.target);

    performAction(async () => {
        await apiRequest('POST', '/admin/users', {
            username: formData.get('username'),
            password: formData.get('password'),
            role: formData.get('role')
        });

        event.target.reset();
    });
});

// Obsługa przycisków w tabelach. Zdarzenie jest podpięte do dokumentu,
// ponieważ zawartość tabel jest tworzona ponownie po każdym odświeżeniu.
document.addEventListener('click', (event) => {
    const button = event.target.closest('button[data-action]');

    if (!button) {
        return;
    }

    const action = button.dataset.action;
    const id = Number(button.dataset.id);

    const getDelay = () => ({
        delaySeconds: Number($('#delay').value) || 0
    });

    switch (action) {
        case 'job-details':
            selectedJobId = id;
            refreshCurrentTab();
            break;

        case 'job-cancel':
            performAction(() => apiRequest('POST', `/jobs/${id}/cancel`));
            break;

        case 'job-delete':
            if (confirm(`Usunąć zadanie #${id}?`)) {
                if (selectedJobId === id) {
                    selectedJobId = null;
                    $('#jobDetails').hidden = true;
                }

                performAction(() => apiRequest('DELETE', '/jobs/' + id));
            }
            break;

        case 'node-freeze':
            performAction(() => apiRequest(
                'POST',
                `/admin/nodes/${id}/freeze`,
                getDelay()
            ));
            break;

        case 'node-unfreeze':
            performAction(() => apiRequest(
                'POST',
                `/admin/nodes/${id}/unfreeze`,
                {}
            ));
            break;

        case 'node-kill':
            performAction(() => apiRequest(
                'POST',
                `/admin/nodes/${id}/kill`,
                getDelay()
            ));
            break;

        case 'node-close':
            performAction(() => apiRequest(
                'POST',
                `/admin/nodes/${id}/close`,
                {}
            ));
            break;

        case 'node-delete':
            performAction(() => apiRequest('DELETE', '/admin/nodes/' + id));
            break;

        case 'user-delete':
            if (confirm(`Usunąć użytkownika #${id}?`)) {
                performAction(() => apiRequest('DELETE', '/admin/users/' + id));
            }
            break;

        case 'user-password':
            openPasswordDialog(id, button.dataset.name);
            break;
    }
});

document.addEventListener('change', (event) => {
    if (event.target.dataset.action === 'user-role') {
        const userId = event.target.dataset.id;

        performAction(() => apiRequest('PUT', '/admin/users/' + userId, {
            role: event.target.value
        }));
    }
});

function openPasswordDialog(userId, username) {
    passwordTargetUserId = userId ?? null;

    $('#passwordDialogTitle').textContent = userId
        ? `Nowe hasło dla ${username}`
        : 'Zmiana hasła';

    $('#currentPasswordWrapper').hidden = Boolean(userId);
    $('#passwordForm').reset();
    $('#passwordDialog').showModal();
}

$('#changePasswordButton').addEventListener('click', () => {
    openPasswordDialog(null);
});

$('#cancelPasswordButton').addEventListener('click', () => {
    $('#passwordDialog').close();
});

$('#passwordForm').addEventListener('submit', async (event) => {
    if (event.submitter?.value !== 'ok') {
        return;
    }

    const formData = new FormData(event.target);

    try {
        if (passwordTargetUserId) {
            await apiRequest(
                'PUT',
                '/admin/users/' + passwordTargetUserId,
                { password: formData.get('next') }
            );
        } else {
            await apiRequest('POST', '/auth/password', {
                currentPassword: formData.get('current'),
                newPassword: formData.get('next')
            });
        }
    } catch (error) {
        showError(error.message);
    }
});

(async function initializeApplication() {
    try {
        currentUser = await apiRequest('GET', '/auth/me');
        setupApplication();
    } catch {
        showLoginScreen();
    }

    setInterval(refreshCurrentTab, 1500);
})();
