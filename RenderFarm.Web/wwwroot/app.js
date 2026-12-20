const $ = (selector) => document.querySelector(selector);

// API data is inserted into HTML in several places. Escaping protects
// against treating it as HTML code.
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
    Queued: 'Queued',
    Running: 'Running',
    Completed: 'Completed',
    Aborted: 'Aborted',
    Cancelled: 'Cancelled',
    Pending: 'Pending',
    Assigned: 'Assigned',
    Idle: 'Idle',
    Busy: 'Busy',
    Dead: 'Dead',
    User: 'User',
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
    return date ? new Date(date).toLocaleString('en-GB') : '–';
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
        throw new Error('Unable to connect to the server.');
    }

    if (response.status === 401 && url !== '/auth/login') {
        currentUser = null;
        showLoginScreen();
        throw new Error('Your session has expired. Please log in again.');
    }

    if (response.status === 204 || response.status === 202) {
        return null;
    }

    const responseData = await response.json().catch(() => null);

    if (!response.ok) {
        throw new Error(
            responseData?.error || `Server error (${response.status}).`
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
            ['overview', 'Overview'],
            ['jobs', 'Jobs'],
            ['nodes', 'Nodes'],
            ['users', 'Users']
        ]
        : [
            ['jobs', 'My Jobs']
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
        ['Idle Nodes', statistics.nodesIdle],
        ['Busy Nodes', statistics.nodesBusy],
        ['Dead Nodes', statistics.nodesDead],
        ['Queued Jobs', statistics.jobsQueued],
        ['Running Jobs', statistics.jobsRunning],
        ['Completed Jobs', statistics.jobsCompleted],
        ['Aborted Jobs', statistics.jobsAborted],
        ['Cancelled Jobs', statistics.jobsCancelled],
        ['Pending Subtasks', statistics.subTasksPending],
        ['Assigned Subtasks', statistics.subTasksAssigned],
        ['Completed Subtasks', statistics.subTasksCompleted]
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
        ? 'All Jobs'
        : 'My Jobs';

    $('#jobsHead').innerHTML = `
    <tr>
      <th>ID</th>
      ${isAdmin ? '<th>Owner</th>' : ''}
      <th>Status</th>
      <th>Priority</th>
      <th>Frames</th>
      <th>Nodes</th>
      <th>Progress</th>
      <th>Created</th>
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
          Details
        </button>

        ${isJobFinished(job.status)
            ? `<button type="button" data-action="job-delete" data-id="${job.id}">Delete</button>`
            : `<button type="button" data-action="job-cancel" data-id="${job.id}">Cancel</button>`
        }
      </td>
    </tr>
  `).join('') || `
    <tr>
      <td colspan="9" class="muted">No jobs found.</td>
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
            `Job #${details.job.id} – Subtasks`;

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
        <button type="button" data-action="node-freeze" data-id="${node.id}">Freeze</button>
        <button type="button" data-action="node-unfreeze" data-id="${node.id}">Unfreeze</button>
        <button type="button" data-action="node-kill" data-id="${node.id}">Kill</button>
        <button type="button" data-action="node-close" data-id="${node.id}">Close</button>

        ${node.state === 'Dead'
            ? `<button type="button" data-action="node-delete" data-id="${node.id}">Delete</button>`
            : ''
        }
      </td>
    </tr>
  `).join('') || `
    <tr>
      <td colspan="7" class="muted">No nodes found. Add nodes above.</td>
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
          Set Password
        </button>

        <button type="button" data-action="user-delete" data-id="${user.id}">
          Delete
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

// Handle table buttons. The event listener is attached to the document
// because table contents are recreated after every refresh.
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
            if (confirm(`Are you sure you want to delete job #${id}?`)) {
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
            if (confirm(`Are you sure you want to delete user #${id}?`)) {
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
        ? `New Password for ${username}`
        : 'Change Password';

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