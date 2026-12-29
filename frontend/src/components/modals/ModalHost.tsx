import { useEffect } from 'react';
import { bindModalEscape } from '@launcher-kit/ui';
import { AnimatePresence } from 'framer-motion';
import { useLauncherStore } from '../../store/useLauncherStore';
import { AccountManagerModal } from './AccountManagerModal';
import { GlobalSettingsModal } from './GlobalSettingsModal';
import { ManageToolsModal } from './ManageToolsModal';
import { ModalBackdrop } from './ModalShell';
import { PlaytimeModal } from './PlaytimeModal';
import { ServerSettingsModal } from './ServerSettingsModal';

export function ModalHost() {
  const modal = useLauncherStore((s) => s.modal);
  const closeModal = useLauncherStore((s) => s.closeModal);

  useEffect(() => {
    if (modal) return bindModalEscape(window, closeModal);
  }, [modal, closeModal]);

  return (
    <AnimatePresence>
      {modal && (
        <div key="overlay" className="absolute inset-0 z-50">
          <ModalBackdrop />
          {modal === 'accounts' && <AccountManagerModal key="accounts" />}
          {modal === 'serverSettings' && <ServerSettingsModal key="serverSettings" />}
          {modal === 'globalSettings' && <GlobalSettingsModal key="globalSettings" />}
          {modal === 'playtime' && <PlaytimeModal key="playtime" />}
          {modal === 'manageTools' && <ManageToolsModal key="manageTools" />}
        </div>
      )}
    </AnimatePresence>
  );
}
